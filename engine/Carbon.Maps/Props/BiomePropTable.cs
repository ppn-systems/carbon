// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Props;

/// <summary>Everything a biome can grow or expose: ore veins and vegetation layers.</summary>
/// <param name="VeinThreshold">Mineral noise above which the ground forms an active vein.</param>
/// <param name="VeinExclusive">Whether a vein node never hosts vegetation, even when no ore matched.</param>
/// <param name="Ores">Vein node candidates, tried in order.</param>
/// <param name="Layers">Vegetation layers, tried in order.</param>
public sealed record BiomePropTable(float VeinThreshold, bool VeinExclusive, PropRule[] Ores, PropLayer[] Layers)
{
    /// <summary>A biome with no props at all (water).</summary>
    public static readonly BiomePropTable Empty = new(1f, true, [], []);

    /// <summary>Returns the index of the first candidate matching the roll and foliage, or -1.</summary>
    internal static int Pick(ReadOnlySpan<PropRule> rules, float roll, float foliage)
    {
        for (int i = 0; i < rules.Length; i++)
        {
            if (roll < rules[i].MaxRoll && foliage >= rules[i].MinFoliage)
            {
                return i;
            }
        }

        return -1;
    }
}
