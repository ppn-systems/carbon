// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Terrain.Seams;

/// <summary>Who gives way where two grounds meet at one height.</summary>
internal static class SeamStrength
{
    /// <summary>
    /// Gets how strongly a biome lies over a neighbour (higher wins): snow, grass, forest, swamp, sand, rock, ash.
    /// Zero for water and for the biomes that neither give nor take.
    /// </summary>
    public static int Of(BiomeKind biome)
    {
        int family = biome switch
        {
            BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => 7,
            BiomeKind.LushPlains or BiomeKind.BlossomWoods or BiomeKind.Savanna => 6,
            BiomeKind.AncientForest or BiomeKind.TropicalJungle => 5,
            BiomeKind.MistySwamp => 4,
            BiomeKind.BeachSand or BiomeKind.DuneDesert => 3,
            BiomeKind.RedMesa => 2,
            BiomeKind.VolcanicAshland => 1,
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss or BiomeKind.Cavern or
                BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or BiomeKind.SeaOfFire or _ => 0,
        };

        // Two biomes of one family still have one winner.
        return family == 0 ? 0 : (family * 32) + (int)biome;
    }

    /// <summary>Gets whether a biome casts a shade where it lies over a neighbour (grass stands above the ground).</summary>
    public static bool CastsShade(BiomeKind biome) => biome is BiomeKind.LushPlains or BiomeKind.BlossomWoods or
        BiomeKind.Savanna or BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.MistySwamp;

    /// <summary>Gets whether a tile takes part in seams at all.</summary>
    public static bool Takes(in MapTile tile) => !tile.IsSolid && Of(tile.Biome) > 0;

    /// <summary>Gets whether two tiles meet in a seam: both take part, at one height, of different biomes.</summary>
    public static bool Meet(in MapTile a, in MapTile b) =>
        Takes(in a) && Takes(in b) && a.HeightLevel == b.HeightLevel && a.Biome != b.Biome;
}
