// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// How deep one stands in lava (ADR-227 D8), read from how far the shore is, as shallow water is: the world holds no
/// depth of its own for it. The server and the client's prediction read it, and the picture. Allocation-free.
/// </summary>
public static class LavaWading
{
    /// <summary>The depth at the very edge: one sinks a little with the first step.</summary>
    public const float ShoreDepth = 0.22f;

    private const int Reach = 2; // tiles; covers WaterWading.ShoreRampTiles

    /// <summary>
    /// Gets the depth at <paramref name="position"/>: 0 out of the lava, else <see cref="ShoreDepth"/> at the shore and 1
    /// from <see cref="WaterWading.ShoreRampTiles"/> tiles in.
    /// </summary>
    /// <param name="world">The streaming world.</param>
    /// <param name="position">Position in world units.</param>
    public static float DepthAt(ChunkWorld2D world, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(world);
        return DepthAt(world.Ground, position);
    }

    internal static float DepthAt(TileGround ground, Vector2 position)
    {
        float size = ground.TileSize;
        (int tx, int ty) = TileSpace.TileOf(position, size);
        if (!IsLava(ground, tx, ty))
        {
            return 0f;
        }

        float toShore = Reach * size;
        for (int dy = -Reach; dy <= Reach; dy++)
        {
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                if ((dx == 0 && dy == 0) || IsLava(ground, tx + dx, ty + dy))
                {
                    continue;
                }

                // Distance from the position to the neighbour tile's square.
                float minX = (tx + dx) * size;
                float minY = (ty + dy) * size;
                float ex = MathF.Max(MathF.Max(minX - position.X, position.X - (minX + size)), 0f);
                float ey = MathF.Max(MathF.Max(minY - position.Y, position.Y - (minY + size)), 0f);
                toShore = MathF.Min(toShore, MathF.Sqrt((ex * ex) + (ey * ey)));
            }
        }

        return MathF.Max(ShoreDepth, WaterWading.DepthFromDistances(toShore, Reach * size, size));
    }

    private static bool IsLava(TileGround ground, int tileX, int tileY)
    {
        MapTile tile = ground.PeekTile(tileX, tileY);
        return BiomeLand.IsLava(in tile);
    }
}
