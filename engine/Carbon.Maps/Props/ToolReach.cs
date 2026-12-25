// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Props;

/// <summary>
/// How far a tool swing reaches, shared by the server's harvest check and the client's prediction so the client never
/// predicts a strike the server refuses: a tile is in reach when its centre is within <see cref="Px"/> world units of the
/// player's centre.
/// </summary>
public static class ToolReach
{
    /// <summary>Reach of a tool swing in world units, player centre to tile centre.</summary>
    public const float Px = 52f;

    /// <summary>How many tiles a swing tries.</summary>
    public const int SwingTileCount = 4;

    private const float ProbeDistance = 24f;

    /// <summary>
    /// Writes the tiles a swing tries, in order: the aimed one, then the one ahead of the player and one to each side of it.
    /// Each still has to be within reach.
    /// </summary>
    /// <param name="aimAt">The aimed point in world units.</param>
    /// <param name="from">The player's centre in world units.</param>
    /// <param name="direction">Unit direction of the swing.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="tiles">At least <see cref="SwingTileCount"/> entries.</param>
    public static void CollectSwingTiles(Vector2 aimAt, Vector2 from, Vector2 direction, float tileSize, Span<(int X, int Y)> tiles)
    {
        Vector2 side = new(-direction.Y, direction.X);
        ReadOnlySpan<Vector2> points =
        [
            aimAt,
            from + (direction * ProbeDistance),
            from + (((direction * 0.85f) + (side * 0.52f)) * ProbeDistance),
            from + (((direction * 0.85f) - (side * 0.52f)) * ProbeDistance),
        ];

        for (int i = 0; i < points.Length; i++)
        {
            tiles[i] = ((int)MathF.Floor(points[i].X / tileSize), (int)MathF.Floor(points[i].Y / tileSize));
        }
    }

    /// <summary>Returns whether the centre of tile (<paramref name="tileX"/>, <paramref name="tileY"/>) is within reach.</summary>
    /// <param name="playerPos">The player's centre in world units.</param>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="tileSize">World units per tile.</param>
    public static bool IsWithin(Vector2 playerPos, int tileX, int tileY, float tileSize)
    {
        Vector2 tileCentre = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        return Vector2.DistanceSquared(playerPos, tileCentre) <= Px * Px;
    }
}
