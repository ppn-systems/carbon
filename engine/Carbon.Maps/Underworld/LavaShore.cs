// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Underworld;

/// <summary>The edge of the lava (ADR-227 D8): where what is put down in it lies instead. Reading it allocates nothing.</summary>
public static class LavaShore
{
    // Wider than the widest lake is across, pools that run into it included.
    private const int ReachTiles = 48;

    /// <summary>Gets whether a place lies on lava.</summary>
    /// <param name="world">The world of the place.</param>
    /// <param name="position">A place in world coordinates.</param>
    public static bool IsInLava(ChunkWorld2D world, Vector2 position)
    {
        System.ArgumentNullException.ThrowIfNull(world);
        (int x, int y) = TileSpace.TileOf(position, world.TileSize);
        MapTile tile = world.Ground.PeekTile(x, y);
        return BiomeLand.IsLava(in tile);
    }

    /// <summary>
    /// Gets a place unchanged when it is not on lava, else the middle of the nearest tile one can stand on. It stays as it
    /// was where none is within reach.
    /// </summary>
    /// <param name="world">The world of the place.</param>
    /// <param name="position">A place in world coordinates.</param>
    public static Vector2 Ashore(ChunkWorld2D world, Vector2 position)
    {
        if (!IsInLava(world, position))
        {
            return position;
        }

        (int x, int y) = TileSpace.TileOf(position, world.TileSize);
        Vector2 nearest = position;
        float nearestSq = float.MaxValue;

        // Ring by ring outwards: a ring farther off than the best tile found holds no nearer one.
        for (int ring = 1; ring <= ReachTiles && (ring - 1) * world.TileSize * (ring - 1) * world.TileSize <= nearestSq; ring++)
        {
            for (int step = -ring; step <= ring; step++)
            {
                Consider(world, x + step, y - ring, position, ref nearest, ref nearestSq);
                Consider(world, x + step, y + ring, position, ref nearest, ref nearestSq);
                Consider(world, x - ring, y + step, position, ref nearest, ref nearestSq);
                Consider(world, x + ring, y + step, position, ref nearest, ref nearestSq);
            }
        }

        return nearest;
    }

    private static void Consider(ChunkWorld2D world, int x, int y, Vector2 from, ref Vector2 nearest, ref float nearestSq)
    {
        Vector2 middle = TileSpace.Middle(x, y, world.TileSize);
        float apart = Vector2.DistanceSquared(from, middle);
        if (apart < nearestSq && world.NavGrid.IsWalkable(x, y))
        {
            nearest = middle;
            nearestSq = apart;
        }
    }
}
