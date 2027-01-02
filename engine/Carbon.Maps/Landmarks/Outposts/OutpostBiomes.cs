// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>Which biome gets which outpost (ADR-205 D1): the one table.</summary>
public static class OutpostBiomes
{
    /// <summary>Gets the kind that stands on the biome. <see langword="false"/> where none does.</summary>
    public static bool TryGetKind(BiomeKind biome, out OutpostKind kind)
    {
        (bool stands, kind) = biome switch
        {
            BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.BlossomWoods or BiomeKind.Savanna =>
                (true, OutpostKind.GnollCamp),
            BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks or BiomeKind.RedMesa or BiomeKind.DuneDesert =>
                (true, OutpostKind.BrokenWatchtower),
            BiomeKind.MistySwamp or BiomeKind.TropicalJungle or BiomeKind.VolcanicAshland =>
                (true, OutpostKind.AshenAltar),
            BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.SkyAbyss or BiomeKind.Cavern or
                BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or BiomeKind.SeaOfFire or _ =>
                (false, default),
        };
        return stands;
    }
}
