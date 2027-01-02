// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.App.Hud.Codex.Scenery;

/// <summary>The picture of every biome: its ground and one or two of its own plants or rocks. Water and sky grow none.</summary>
internal static class CodexBiomeScenes
{
    // In the order of the biomes.
    private static readonly CodexScene[] s_scenes =
    [
        new(BiomeKind.DeepOcean),
        new(BiomeKind.ShallowWater),
        Two(BiomeKind.BeachSand, MapPropKind.PalmTree, MapPropKind.DuneGrass),
        Two(BiomeKind.LushPlains, MapPropKind.OakTree, MapPropKind.Bush),
        Two(BiomeKind.AncientForest, MapPropKind.PineTree, MapPropKind.MushroomCluster),
        Two(BiomeKind.MistySwamp, MapPropKind.WillowTree, MapPropKind.MushroomCluster),
        Two(BiomeKind.DuneDesert, MapPropKind.Cactus, MapPropKind.DryBush),
        Two(BiomeKind.RedMesa, MapPropKind.Boulder, MapPropKind.Cactus),
        Two(BiomeKind.TropicalJungle, MapPropKind.PalmTree, MapPropKind.Bush),
        Two(BiomeKind.FrozenTundra, MapPropKind.SnowPine, MapPropKind.Boulder),
        Two(BiomeKind.VolcanicAshland, MapPropKind.BasaltPillar, MapPropKind.DeadTree),
        Two(BiomeKind.AlpinePeaks, MapPropKind.SnowPine, MapPropKind.GlacialCrystal),
        Two(BiomeKind.Savanna, MapPropKind.AcaciaTree, MapPropKind.DryBush),
        Two(BiomeKind.BlossomWoods, MapPropKind.CherryBlossomTree, MapPropKind.Bush),
        new(BiomeKind.SkyAbyss),
        Two(BiomeKind.Cavern, MapPropKind.StalagmiteSpire, MapPropKind.CrystalCluster),
        Two(BiomeKind.GlowcapForest, MapPropKind.GiantGlowcap, MapPropKind.SporePods),
        Two(BiomeKind.SunlessShore, MapPropKind.DrownedPillar, MapPropKind.LightReeds),
        Two(BiomeKind.CrystalForest, MapPropKind.CrystalSpire, MapPropKind.CrystalFan),
        Two(BiomeKind.SeaOfFire, MapPropKind.CinderChimney, MapPropKind.ObsidianBlades),
    ];

    public static CodexScene Of(BiomeKind biome) => s_scenes[Math.Clamp((int)biome, 0, CodexBiomeNames.Count - 1)];

    // The tall one at the back, the low one before it and to the side.
    private static CodexScene Two(BiomeKind ground, MapPropKind tall, MapPropKind low) =>
        new(ground, CodexStamp.Of(tall, 1f, 1.6f), CodexStamp.Of(low, 2.4f, 2f));
}
