// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// The light the pieces of a <see cref="BuildingGrid"/> give, where monsters do not appear (ADR-118 D4). The grid tells it
/// what stands where. Safe to ask from any thread: a cell's array is replaced, never changed, so a query allocates nothing.
/// </summary>
public sealed class StructureLights
{
    private readonly ConcurrentDictionary<(int X, int Y), LightSource[]> _cells = new();
    private readonly StructureCatalog _catalog;
    private readonly int _maxRadius;

    internal StructureLights(StructureCatalog catalog)
    {
        _catalog = catalog;
        foreach (StructureDefinition definition in catalog.Definitions)
        {
            _maxRadius = Math.Max(_maxRadius, definition.LightRadiusTiles);
        }
    }

    /// <summary>Gets whether the tile lies in the light of a structure.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> when a light-giving structure reaches the tile.</returns>
    public bool IsInLight(int worldTileX, int worldTileY)
    {
        if (_cells.IsEmpty)
        {
            return false;
        }

        int minBx = (worldTileX - _maxRadius) >> BuildingGrid.LayoutCellShift;
        int maxBx = (worldTileX + _maxRadius) >> BuildingGrid.LayoutCellShift;
        int minBy = (worldTileY - _maxRadius) >> BuildingGrid.LayoutCellShift;
        int maxBy = (worldTileY + _maxRadius) >> BuildingGrid.LayoutCellShift;
        for (int by = minBy; by <= maxBy; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (!_cells.TryGetValue((bx, by), out LightSource[]? lights))
                {
                    continue;
                }

                for (int i = 0; i < lights.Length; i++)
                {
                    long dx = lights[i].X - worldTileX;
                    long dy = lights[i].Y - worldTileY;
                    if ((dx * dx) + (dy * dy) <= (long)lights[i].Radius * lights[i].Radius)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // Takes note of what stands on a tile now (an empty tile when the piece is gone).
    internal void Note(int worldTileX, int worldTileY, in StructureTile tile) =>
        this.Set(worldTileX, worldTileY, this.RadiusOf(in tile));

    // A furnace gives light only while it burns (its lit state is the open door state, see BuildingGrid.SetFurnaceLit).
    private int RadiusOf(in StructureTile tile) =>
        !tile.IsDestroyed &&
        (tile.Type != StructureKind.Furnace || tile.DoorState == DoorState.Open) &&
        _catalog.TryGet(tile.Type, out StructureDefinition definition)
            ? definition.LightRadiusTiles
            : 0;

    private void Set(int worldTileX, int worldTileY, int radius)
    {
        (int X, int Y) cell = (worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift);
        _ = _cells.TryGetValue(cell, out LightSource[]? lights);
        int at = -1;
        for (int i = 0; lights is not null && i < lights.Length; i++)
        {
            if (lights[i].X == worldTileX && lights[i].Y == worldTileY)
            {
                at = i;
                break;
            }
        }

        if (radius <= 0)
        {
            if (at < 0)
            {
                return;
            }

            if (lights!.Length == 1)
            {
                _ = _cells.TryRemove(cell, out _);
                return;
            }

            LightSource[] fewer = new LightSource[lights.Length - 1];
            Array.Copy(lights, fewer, at);
            Array.Copy(lights, at + 1, fewer, at, fewer.Length - at);
            _cells[cell] = fewer;
            return;
        }

        LightSource light = new(worldTileX, worldTileY, radius);
        if (at >= 0 && lights![at] == light)
        {
            return;
        }

        LightSource[] next = new LightSource[at >= 0 ? lights!.Length : (lights?.Length ?? 0) + 1];
        lights?.CopyTo(next, 0);
        next[at >= 0 ? at : next.Length - 1] = light;
        _cells[cell] = next;
    }
}
