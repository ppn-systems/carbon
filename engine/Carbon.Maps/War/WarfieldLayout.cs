// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.War;

/// <summary>
/// Tile layout of the guild war battlefield (ADR-097 D3): four equal arenas on a 2x2 grid, further apart than the view
/// radius. Each is mirrored west to east, with a camp for each side and three flags on the middle line. Server and
/// client build the same terrain from these numbers.
/// </summary>
public static class WarfieldLayout
{
    /// <summary>Number of arenas, so at most this many wars run at once.</summary>
    public const int ArenaCount = 4;

    /// <summary>Walkable width of one arena, in tiles.</summary>
    public const int Width = 41;

    /// <summary>Walkable height of one arena, in tiles.</summary>
    public const int Height = 27;

    /// <summary>Distance between the same tile of neighbouring arenas, in tiles.</summary>
    public const int Spacing = 96;

    /// <summary>Number of flags in an arena.</summary>
    public const int FlagCount = 3;

    /// <summary>Gets the minimum (north west) tile of an arena.</summary>
    public static (int X, int Y) GetOrigin(int arena)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(arena);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(arena, ArenaCount);
        return (arena % 2 * Spacing, arena / 2 * Spacing);
    }

    /// <summary>Gets the camp tile of a side: 0 in the west, 1 in the east.</summary>
    public static (int X, int Y) GetCampTile(int arena, int side)
    {
        (int x, int y) = GetOrigin(arena);
        return (x + (side == 0 ? 3 : Width - 4), y + (Height / 2));
    }

    /// <summary>Gets the tile of a flag: 0 in the middle, 1 north, 2 south.</summary>
    public static (int X, int Y) GetFlagTile(int arena, int flag)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(flag);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(flag, FlagCount);
        (int x, int y) = GetOrigin(arena);
        int row = flag == 0 ? Height / 2 : flag == 1 ? 4 : Height - 5;
        return (x + (Width / 2), y + row);
    }

    /// <summary>Gets the world position of the middle of a side's camp tile.</summary>
    public static Vector2 GetCampCentre(int arena, int side, float tileSize) => Centre(GetCampTile(arena, side), tileSize);

    /// <summary>Gets the world position of the middle of a flag's tile.</summary>
    public static Vector2 GetFlagCentre(int arena, int flag, float tileSize) => Centre(GetFlagTile(arena, flag), tileSize);

    private static Vector2 Centre((int X, int Y) tile, float tileSize) => TileSpace.Middle(tile.X, tile.Y, tileSize);

    /// <summary>Gets whether a tile is walkable floor of any arena.</summary>
    public static bool IsFloor(int tileX, int tileY)
    {
        if (tileX < 0 || tileY < 0 || tileX >= 2 * Spacing || tileY >= 2 * Spacing)
        {
            return false;
        }

        int x = tileX % Spacing;
        int y = tileY % Spacing;
        if (x >= Width || y >= Height)
        {
            return false;
        }

        // Four stone blocks for cover, mirrored across both axes.
        int fromWest = Math.Min(x, Width - 1 - x);
        int fromNorth = Math.Min(y, Height - 1 - y);
        return fromWest is not (11 or 12) || fromNorth is not (8 or 9);
    }
}
