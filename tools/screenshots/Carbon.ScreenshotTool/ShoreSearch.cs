// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool;

/// <summary>Finds the tile a voyage or a fishing shot starts from, ring by ring around the player.</summary>
internal static class ShoreSearch
{
    private const int Reach = 48;

    /// <summary>Gets the centre of the nearest tile that <paramref name="wanted"/> accepts.</summary>
    public static bool TryFind(ChunkWorld2D world, Vector2 from, Func<ChunkWorld2D, Vector2, bool> wanted, out Vector2 found)
    {
        float tile = world.TileSize;
        int cx = (int)MathF.Floor(from.X / tile);
        int cy = (int)MathF.Floor(from.Y / tile);
        for (int ring = 0; ring <= Reach; ring++)
        {
            float best = float.MaxValue;
            found = default;
            for (int y = -ring; y <= ring; y++)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    if (Math.Max(Math.Abs(x), Math.Abs(y)) != ring)
                    {
                        continue;
                    }

                    Vector2 centre = new((cx + x + 0.5f) * tile, (cy + y + 0.5f) * tile);
                    float distance = Vector2.DistanceSquared(centre, from);
                    if (distance < best && wanted(world, centre))
                    {
                        (best, found) = (distance, centre);
                    }
                }
            }

            if (best < float.MaxValue)
            {
                return true;
            }
        }

        found = default;
        return false;
    }

    /// <summary>Gets whether a tile is dry land with water to stand beside it, to the east.</summary>
    public static bool IsShoreFacingEast(ChunkWorld2D world, Vector2 centre) =>
        world.Water.GetWaterTierAt(centre) == WaterDepthTier.Dry &&
        world.Water.GetWaterTierAt(centre + new Vector2(world.TileSize, 0f)) != WaterDepthTier.Dry &&
        world.Water.GetWaterTierAt(centre + new Vector2(world.TileSize * 3f, 0f)) != WaterDepthTier.Dry;

    /// <summary>Gets whether a tile is shallow water with water further east.</summary>
    public static bool IsShallowFacingEast(ChunkWorld2D world, Vector2 centre) =>
        world.Water.GetWaterTierAt(centre) is WaterDepthTier.Shallow or WaterDepthTier.Shore &&
        world.Water.GetWaterTierAt(centre + new Vector2(world.TileSize * 3f, 0f)) != WaterDepthTier.Dry;
}
