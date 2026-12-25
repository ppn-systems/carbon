// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// Where the player is among the houses: the room a position stands in or is stepping into through an open door, and the
/// house just left. <see cref="Follow"/>, once a frame, is the only thing that changes it.
/// </summary>
internal sealed class PlayerPlace(HousesInView houses, float tileSize)
{
    private const float OpenDoorEntryThresholdPx = 5.5f;

    private static readonly (int X, int Y)[] s_cardinal = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    // Houses by their bounds: their place in the list changes with every scan.
    private TileBounds? _standing;
    private TileBounds? _left;

    /// <summary>Gets the building the player of the last <see cref="Follow"/> stands in, or -1.</summary>
    public int Standing => _standing is { } bounds ? houses.IndexOfBuilding(bounds) : -1;

    /// <summary>Gets the building the player stands in, or the one just left while the darkness around it fades, or -1.</summary>
    public int ActiveOrFading => _left is { } bounds ? houses.IndexOfBuilding(bounds) : -1;

    /// <summary>Follows the player for one frame.</summary>
    /// <param name="grid">The building grid.</param>
    /// <param name="playerWorld">Local player position in world pixels.</param>
    /// <param name="interiorBlend">How far the view is still the one from inside, 0..1.</param>
    public void Follow(BuildingGrid grid, Vector2 playerWorld, float interiorBlend)
    {
        ArgumentNullException.ThrowIfNull(grid);
        int building = this.BuildingAt(grid, playerWorld);
        _standing = building >= 0 ? houses.BoundsOf(building) : null;
        if (_standing is not null)
        {
            _left = _standing;
        }
        else if (interiorBlend <= 0.005f)
        {
            _left = null;
        }
    }

    /// <summary>Gets the building bounds (in world pixels) the position stands in or is stepping into.</summary>
    public bool TryGetBuildingBounds(BuildingGrid? grid, Vector2 worldPos, out RectangleF bounds)
    {
        int building = this.BuildingAt(grid, worldPos);
        if (building < 0)
        {
            bounds = default;
            return false;
        }

        (int minX, int minY, int maxX, int maxY) = houses.BoundsOf(building);
        bounds = new RectangleF(minX * tileSize, minY * tileSize, (maxX - minX + 1) * tileSize, (maxY - minY + 1) * tileSize);
        return true;
    }

    private int BuildingAt(BuildingGrid? grid, Vector2 worldPos)
    {
        int ptx = (int)MathF.Floor(worldPos.X / tileSize);
        int pty = (int)MathF.Floor(worldPos.Y / tileSize);
        if (houses.TryGetRoomOfTile(ptx, pty, out int room))
        {
            return houses.BuildingOf(room);
        }

        if (grid is null)
        {
            return -1;
        }

        for (int i = 0; i < s_cardinal.Length; i++)
        {
            int nx = ptx + s_cardinal[i].X;
            int ny = pty + s_cardinal[i].Y;
            if (!houses.IsFloorTile(nx, ny) &&
                houses.TryGetRoomOfTile(nx, ny, out int beyond) &&
                grid.TryGetStructure(nx, ny, out StructureTile door) &&
                !door.IsDestroyed &&
                door.Category == StructureCategory.Door &&
                door.DoorState != DoorState.Closed &&
                this.IsAtThreshold(worldPos, nx, ny, alongX: s_cardinal[i].X != 0))
            {
                return houses.BuildingOf(beyond);
            }
        }

        return -1;
    }

    // In line with the doorway and no further than the threshold from it.
    private bool IsAtThreshold(Vector2 worldPos, int doorX, int doorY, bool alongX)
    {
        float x0 = doorX * tileSize;
        float y0 = doorY * tileSize;
        float x1 = (doorX + 1) * tileSize;
        float y1 = (doorY + 1) * tileSize;
        bool aligned = alongX
            ? worldPos.Y >= y0 + 3f && worldPos.Y <= y1 - 3f
            : worldPos.X >= x0 + 3f && worldPos.X <= x1 - 3f;
        float distance = alongX
            ? MathF.Max(MathF.Max(x0 - worldPos.X, worldPos.X - x1), 0f)
            : MathF.Max(MathF.Max(y0 - worldPos.Y, worldPos.Y - y1), 0f);
        return aligned && distance <= OpenDoorEntryThresholdPx;
    }
}
