// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Audio.Environment;

/// <summary>Finds the nearest lava around the hero.</summary>
public static class LavaSearch
{
    /// <summary>Tiles around the hero in which lava is heard.</summary>
    public const int RadiusTiles = 6;

    /// <summary>Looks around the hero's tile and answers with the middle of the nearest lava tile.</summary>
    /// <param name="world">Tiles of the world.</param>
    /// <param name="heroTileX">Hero tile X.</param>
    /// <param name="heroTileY">Hero tile Y.</param>
    public static Vector2? Nearest(ChunkWorld2D world, int heroTileX, int heroTileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        Vector2? lava = null;
        int nearest = int.MaxValue;
        for (int dy = -RadiusTiles; dy <= RadiusTiles; dy++)
        {
            for (int dx = -RadiusTiles; dx <= RadiusTiles; dx++)
            {
                int d2 = (dx * dx) + (dy * dy);
                if (d2 < nearest && BiomeLand.IsLava(world.Ground.PeekTile(heroTileX + dx, heroTileY + dy)))
                {
                    nearest = d2;
                    lava = new Vector2((heroTileX + dx + 0.5f) * world.TileSize, (heroTileY + dy + 0.5f) * world.TileSize);
                }
            }
        }

        return lava;
    }
}
