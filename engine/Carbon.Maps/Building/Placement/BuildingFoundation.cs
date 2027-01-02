// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Domain service evaluating what the ground of a biome can bear.
/// Zero heap allocations.
/// </summary>
public static class BuildingFoundation
{
    /// <summary>
    /// Resolves the terrain load-bearing affordance provided by a biome type.
    /// </summary>
    /// <param name="biome">The biome type of the terrain tile.</param>
    /// <returns>The affordance rating.</returns>
    public static TerrainAffordance GetAffordance(BiomeKind biome) => biome switch
    {
        BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.SkyAbyss => TerrainAffordance.None,
        BiomeKind.DuneDesert or BiomeKind.MistySwamp or BiomeKind.BeachSand => TerrainAffordance.Medium,
        BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.RedMesa or
        BiomeKind.TropicalJungle or BiomeKind.FrozenTundra or BiomeKind.VolcanicAshland or
        BiomeKind.AlpinePeaks or BiomeKind.Savanna or BiomeKind.BlossomWoods or
        BiomeKind.Cavern or BiomeKind.GlowcapForest or BiomeKind.SunlessShore or BiomeKind.CrystalForest or
        BiomeKind.SeaOfFire => TerrainAffordance.Heavy,
        _ => TerrainAffordance.Heavy
    };

    /// <summary>Gets whether a farm plot can be dug in this ground (ADR-103 D1).</summary>
    public static bool IsFarmland(BiomeKind biome) =>
        biome is BiomeKind.LushPlains or BiomeKind.AncientForest or BiomeKind.Savanna or
            BiomeKind.BlossomWoods or BiomeKind.TropicalJungle or BiomeKind.MistySwamp;
}
