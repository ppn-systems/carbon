// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>What the sky does to one tile, asked once when its chunk is baked.</summary>
internal static class SkyReachRule
{
    /// <summary>Gets what the sky does to the ground of the tile at (<paramref name="wtx"/>, <paramref name="wty"/>).</summary>
    public static SkyReach Of(ChunkWorld2D world, int wtx, int wty, in MapTile tile)
    {
        if (world.Buildings.Roofs.IsRoofedAt(wtx, wty) || WaterWading.IsWater(tile.Biome) || tile.Biome == BiomeKind.Cavern)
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
