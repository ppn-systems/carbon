// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Threading;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Where the campfires and the armed spike traps of a <see cref="BuildingGrid"/> stand. The grid tells it what stands
/// where. Safe to ask from any thread.
/// </summary>
public sealed class FireAndTrapIndex
{
    private readonly ConcurrentDictionary<(int X, int Y), byte> _campfires = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _campfireCells = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _traps = new();
    private int _trapCount;

    internal FireAndTrapIndex()
    {
    }

    /// <summary>Gets whether at least one intact spike trap is placed.</summary>
    public bool HasActiveTraps => Volatile.Read(ref _trapCount) > 0;

    /// <summary>Gets whether a campfire burns within a radius of the tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="radiusTiles">The radius in tiles.</param>
    /// <returns><see langword="true"/> when one does.</returns>
    public bool IsNearCampfire(int worldTileX, int worldTileY, int radiusTiles)
    {
        if (radiusTiles < 0 || _campfires.IsEmpty || !this.HasCampfireCellNear(worldTileX, worldTileY, radiusTiles))
        {
            return false;
        }

        long rSq = (long)radiusTiles * radiusTiles;
        for (int dy = -radiusTiles; dy <= radiusTiles; dy++)
        {
            long dySq = (long)dy * dy;
            for (int dx = -radiusTiles; dx <= radiusTiles; dx++)
            {
                if (((long)dx * dx) + dySq <= rSq && _campfires.ContainsKey((worldTileX + dx, worldTileY + dy)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Takes note of what stands on a tile now (an empty tile when the piece is gone).
    internal void Note(int worldTileX, int worldTileY, in StructureTile tile)
    {
        if (tile.Type == StructureKind.Campfire && !tile.IsDestroyed)
        {
            _campfires[(worldTileX, worldTileY)] = 1;
            _campfireCells[(worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift)] = 1;
        }
        else
        {
            _ = _campfires.TryRemove((worldTileX, worldTileY), out _);
        }

        if (tile.Type == StructureKind.SpikeTrap && tile.IsOccupied && !tile.IsDestroyed)
        {
            if (_traps.TryAdd((worldTileX, worldTileY), 1))
            {
                _ = Interlocked.Increment(ref _trapCount);
            }
        }
        else if (_traps.TryRemove((worldTileX, worldTileY), out _))
        {
            _ = Interlocked.Decrement(ref _trapCount);
        }
    }

    private bool HasCampfireCellNear(int worldTileX, int worldTileY, int radiusTiles)
    {
        int minBx = (worldTileX - radiusTiles) >> BuildingGrid.LayoutCellShift;
        int maxBx = (worldTileX + radiusTiles) >> BuildingGrid.LayoutCellShift;
        int minBy = (worldTileY - radiusTiles) >> BuildingGrid.LayoutCellShift;
        int maxBy = (worldTileY + radiusTiles) >> BuildingGrid.LayoutCellShift;
        for (int by = minBy; by <= maxBy; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (_campfireCells.ContainsKey((bx, by)))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
