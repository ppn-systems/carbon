// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>What the sky does to one tile, asked when a chunk is baked.</summary>
internal static class SkyReachRule
{
    private const int BankSearch = 3;

    /// <summary>Gets what the sky does to the ground of a tile, under a roof or not.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static SkyReach Of(in MapTile tile, bool roofed)
    {
        if (roofed || WaterWading.IsWater(tile.Biome) || tile.Biome == BiomeKind.Cavern)
        {
            return SkyReach.Sheltered;
        }

        if (SnowLand.Is(tile.Biome))
        {
            return SkyReach.Snows;
        }

        return tile.Biome is BiomeKind.BeachSand or BiomeKind.DuneDesert ? SkyReach.Soaks : SkyReach.Wets;
    }

    /// <summary>
    /// Gets what the sky does to the bank of a water tile, for the shore that tile draws and for a deck laid over it: the
    /// reach of the first dry land beside it, searched ring by ring, and wet where none is near.
    /// </summary>
    public static SkyReach Bank(ChunkWorld2D world, int tx, int ty)
    {
        ArgumentNullException.ThrowIfNull(world);
        for (int ring = 1; ring <= BankSearch; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    MapTile beside = world.Ground.PeekTile(tx + dx, ty + dy);
                    if (!WaterWading.IsWater(beside.Biome) && beside.Biome != BiomeKind.Cavern)
                    {
                        return Of(in beside, roofed: false);
                    }
                }
            }
        }

        return SkyReach.Wets;
    }

    /// <summary>Gets what the sky does to a floor laid there: one the rain wets also shines.</summary>
    public static SkyReach Floor(SkyReach ground) => ground is SkyReach.Wets or SkyReach.Soaks ? SkyReach.Paved : ground;

    /// <summary>Gets what the sky does to something upright there: snow does not lie on it.</summary>
    public static SkyReach Upright(SkyReach ground) => ground == SkyReach.Snows ? SkyReach.Sheltered : ground;
}
