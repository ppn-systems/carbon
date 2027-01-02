// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

using Carbon.Maps.Data;

namespace Carbon.Maps.Biomes;

/// <summary>What kind of land a biome is, asked in one place so that a new biome is classed once (ADR-227).</summary>
public static class BiomeLand
{
    /// <summary>Gets how many biomes there are: the length of an array indexed by <see cref="BiomeKind"/>.</summary>
    public static int Count { get; } = Enum.GetValues<BiomeKind>().Length;

    /// <summary>Gets whether the land lies under the ground, where no sky is.</summary>
    public static bool IsUnderground(BiomeKind biome) =>
        biome is BiomeKind.Cavern or BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or BiomeKind.SeaOfFire;

    /// <summary>Gets whether the land is a region of the underworld, below the mines.</summary>
    public static bool IsDeep(BiomeKind biome) => biome != BiomeKind.Cavern && IsUnderground(biome);

    /// <summary>
    /// Gets whether the land is open surface land, where something can be set up under the sky: neither under the ground,
    /// nor water, nor the shore, nor the void around the sky islands.
    /// </summary>
    public static bool IsOpenSurface(BiomeKind biome) =>
        !IsUnderground(biome) &&
        biome is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.SkyAbyss);

    /// <summary>Gets whether the land is one of the four of the underworld (ADR-227 D6).</summary>
    public static bool IsUnderworld(BiomeKind biome) =>
        biome is BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or BiomeKind.SeaOfFire;

    /// <summary>
    /// Gets whether a tile is lava (ADR-227 D8): solid ground of the underworld no higher than the floor, where rock
    /// stands above it and water has biomes of its own.
    /// </summary>
    public static bool IsLava(in MapTile tile) => tile.IsSolid && tile.HeightLevel == 0 && IsUnderworld(tile.Biome);
}
