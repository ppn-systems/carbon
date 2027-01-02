// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Application.World.Shrines;

/// <summary>Which blessing a shrine gives, by the biome it stands in (ADR-126 D11).</summary>
internal static class ShrineBlessings
{
    public const string Bounty = "shrine_bounty";
    public const string Stride = "shrine_stride";
    public const string Vigor = "shrine_vigor";
    public const string Sight = "shrine_sight";

    /// <summary>Every blessing; a character holds at most one of them.</summary>
    public static readonly string[] All = [Bounty, Stride, Vigor, Sight];

    public static string ForBiome(BiomeKind biome) => biome switch
    {
        BiomeKind.AncientForest or BiomeKind.BlossomWoods or BiomeKind.TropicalJungle => Bounty,
        BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks => Vigor,
        BiomeKind.MistySwamp or BiomeKind.Cavern or BiomeKind.VolcanicAshland or BiomeKind.GlowcapForest or BiomeKind.SunlessShore or
            BiomeKind.CrystalForest or BiomeKind.SeaOfFire => Sight,
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.LushPlains or
            BiomeKind.DuneDesert or BiomeKind.RedMesa or BiomeKind.Savanna or BiomeKind.SkyAbyss => Stride,
        _ => Stride,
    };
}
