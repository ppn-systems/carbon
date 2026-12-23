// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Tower;

namespace Carbon.Maps.Rift;

/// <summary>
/// Tile layout of the rift world (ADR-106 D2): eight zones, one row each, of four rooms. Every room is a tower arena, far
/// enough from the others that nothing in one is seen or hit from another. Server and client build the same terrain.
/// </summary>
public static class RiftArenaLayout
{
    /// <summary>Number of zones, so at most this many runs at once.</summary>
    public const int ZoneCount = 8;

    /// <summary>Rooms of one zone.</summary>
    public const int RoomsPerZone = 4;

    /// <summary>Walkable width and height of one room, in tiles.</summary>
    public const int RoomSize = TowerArenaLayout.ArenaSize;

    /// <summary>Distance between the same tile of neighbouring rooms, in tiles (beyond the 24-tile view radius).</summary>
    public const int Spacing = TowerArenaLayout.Spacing;

    /// <summary>Poison pools of a room under the toxic floor rule.</summary>
    public const int PoolCount = 4;

    /// <summary>Radius of a pool, in tiles.</summary>
    public const float PoolRadiusTiles = 2f;

    /// <summary>Gets the minimum (top left) walkable tile of a room.</summary>
    public static (int X, int Y) GetOrigin(int zone, int room)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(zone);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(zone, ZoneCount);
        ArgumentOutOfRangeException.ThrowIfNegative(room);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(room, RoomsPerZone);
        return (room * Spacing, zone * Spacing);
    }

    /// <summary>Gets the tile a member appears on: the south side of the room, side by side.</summary>
    public static (int X, int Y) GetEntryTile(int zone, int room, int member)
    {
        (int x, int y) = GetOrigin(zone, room);
        return (x + (RoomSize / 2) - 2 + member, y + RoomSize - 3);
    }

    /// <summary>Gets the tile of spawn point <paramref name="ordinal"/>: rows across the north half.</summary>
    public static (int X, int Y) GetSpawnTile(int zone, int room, int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        (int x, int y) = GetOrigin(zone, room);
        const int PerRow = 5;
        int column = ordinal % PerRow;
        int row = ordinal / PerRow % 3;
        return (x + 2 + (column * 4), y + 2 + (row * 3));
    }

    /// <summary>Gets the centre of a pool, in tiles from the room's origin: one toward each corner.</summary>
    public static (float X, float Y) GetPoolOffset(int pool) =>
        (pool % 2 == 0 ? RoomSize * 0.25f : RoomSize * 0.75f, pool < 2 ? RoomSize * 0.3f : RoomSize * 0.68f);

    /// <summary>Gets whether a tile is walkable floor of any room.</summary>
    public static bool TryGetRoom(int tileX, int tileY, out int zone, out int room)
    {
        zone = -1;
        room = -1;
        if (tileX < 0 || tileY < 0 ||
            tileX >= RoomsPerZone * Spacing || tileY >= ZoneCount * Spacing ||
            tileX % Spacing >= RoomSize || tileY % Spacing >= RoomSize)
        {
            return false;
        }

        zone = tileY / Spacing;
        room = tileX / Spacing;
        return true;
    }
}
