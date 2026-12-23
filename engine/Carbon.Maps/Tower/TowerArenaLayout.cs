// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Tower;

/// <summary>
/// Tile layout of the challenge tower world (ADR-095 D2): 16 square arenas on a 4x4 grid, far enough apart that two runs
/// never see or hit each other. Server and client build the same terrain from these numbers.
/// </summary>
public static class TowerArenaLayout
{
    /// <summary>Number of arenas, so at most this many runs at once.</summary>
    public const int ArenaCount = 16;

    /// <summary>Arenas on each axis of the grid.</summary>
    public const int ArenasPerRow = 4;

    /// <summary>Walkable width and height of one arena, in tiles.</summary>
    public const int ArenaSize = 20;

    /// <summary>Distance between the same tile of neighbouring arenas, in tiles (beyond the 24-tile view radius).</summary>
    public const int Spacing = 64;

    /// <summary>Gets the minimum (top left) walkable tile of an arena.</summary>
    public static (int X, int Y) GetOrigin(int arena)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(arena);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(arena, ArenaCount);
        return (arena % ArenasPerRow * Spacing, arena / ArenasPerRow * Spacing);
    }

    /// <summary>Gets the tile a climber appears on: the south side of the arena.</summary>
    public static (int X, int Y) GetEntryTile(int arena)
    {
        (int x, int y) = GetOrigin(arena);
        return (x + (ArenaSize / 2), y + ArenaSize - 3);
    }

    /// <summary>
    /// Gets the tile of spawn point <paramref name="ordinal"/>: rows across the north half, away from the entry tile.
    /// </summary>
    public static (int X, int Y) GetSpawnTile(int arena, int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        (int x, int y) = GetOrigin(arena);
        const int PerRow = 5;
        int column = ordinal % PerRow;
        int row = ordinal / PerRow % 3;
        return (x + 2 + (column * 4), y + 2 + (row * 3));
    }

    /// <summary>Gets whether a tile is walkable floor of any arena.</summary>
    public static bool TryGetArena(int tileX, int tileY, out int arena)
    {
        arena = -1;
        if (tileX < 0 || tileY < 0 ||
            tileX >= ArenasPerRow * Spacing || tileY >= ArenaCount / ArenasPerRow * Spacing ||
            tileX % Spacing >= ArenaSize || tileY % Spacing >= ArenaSize)
        {
            return false;
        }

        arena = (tileY / Spacing * ArenasPerRow) + (tileX / Spacing);
        return true;
    }
}
