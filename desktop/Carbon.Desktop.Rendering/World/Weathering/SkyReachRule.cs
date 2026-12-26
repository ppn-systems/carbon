// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>What the sky does to one tile, asked when a chunk is baked.</summary>
internal static class SkyReachRule
{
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

    /// <summary>Gets what the sky does to something upright there: snow does not lie on it.</summary>
    public static SkyReach Upright(SkyReach ground) => ground == SkyReach.Snows ? SkyReach.Sheltered : ground;
}
