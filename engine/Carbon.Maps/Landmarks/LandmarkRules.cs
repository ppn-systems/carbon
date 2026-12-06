// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// The settlement rules of the world, in priority order. To add a kind of point of interest, add its rule
/// here and its planner in <see cref="LandmarkPlanners"/>.
/// </summary>
public static class LandmarkRules
{
    /// <summary>Gets the rules in priority order.</summary>
    public static ImmutableArray<LandmarkRule> All { get; } =
    [
        // Biome villages: each climate builds a spacious, high-quality settlement safely back from rivers.
        // Stilt houses also stand in the steaming jungle, and desert folk settle farther from scarce water.
        new(PointOfInterestType.SwampVillage, 36, 2.5f) { RequireFlat = true, HeightLevel = 0, RiverAbove = 10f, RiverAtMost = 22f, Biomes = [BiomeType.MistySwamp, BiomeType.TropicalJungle] },
        new(PointOfInterestType.DesertVillage, 36, 2.5f) { RequireFlat = true, HeightLevel = 0, RiverAbove = 10f, RiverAtMost = 40f, Biomes = [BiomeType.DuneDesert, BiomeType.RedMesa] },
        new(PointOfInterestType.SnowVillage, 36, 2.5f) { RequireFlat = true, HeightLevel = 0, RiverAbove = 10f, RiverAtMost = 22f, Biomes = [BiomeType.FrozenTundra] },

        // Village: flat fertile lowland, near water but outside the flood zone.
        new(PointOfInterestType.RiverVillage, 36, 2.5f)
        {
            RequireFlat = true,
            HeightLevel = 0,
            RiverAbove = 10f,
            RiverAtMost = 22f,
            Biomes = [BiomeType.LushPlains, BiomeType.Savanna, BiomeType.BlossomWoods, BiomeType.AncientForest],
            RiverSweetSpot = 15f,
            RiverSlope = 0.1f,
        },

        // Shrine: 7x9 stone sanctuary on high summits, scored below villages.
        new(PointOfInterestType.MountainShrine, 10, 0.5f) { RequireFlat = true, HeightLevel = 2, MinElevation = 0.78f, ScorePerElevation = 1f },
    ];

    /// <summary>Finds the first rule accepting a spot.</summary>
    public static (PointOfInterestType Type, float Score, int Radius) Evaluate(in MapTile tile, float river, bool flat)
    {
        foreach (LandmarkRule rule in All)
        {
            if (rule.Evaluate(tile, river, flat) is float score)
            {
                return (rule.Type, score, rule.Radius);
            }
        }

        return (PointOfInterestType.None, 0f, 0);
    }
}
