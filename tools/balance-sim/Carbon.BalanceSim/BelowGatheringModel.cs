// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;

namespace Carbon.BalanceSim;

/// <summary>
/// Gathering below against gathering above (ADR-227 D11). Below, a hero stands where the monsters fit them, which is where
/// the surface is <see cref="LevelOffset"/> levels weaker, and works whatever vein the generator put there that sells for
/// something. Above, the hero splits the hour between the two best ores of their level. Both are counted at the sale value
/// of what is gathered. A vein below is found <see cref="BalanceProfile.BelowPace"/> times as fast, as it stands along a way.
/// </summary>
internal static class BelowGatheringModel
{
    /// <summary>Lowest acceptable ratio of an hour below to an hour on the surface, on the average of all rows.</summary>
    public const double MinMean = 1.2d;

    /// <summary>Highest acceptable ratio on the average of all rows.</summary>
    public const double MaxMean = 1.4d;

    /// <summary>Lowest acceptable ratio of one region at one level.</summary>
    public const double MinRatio = 1.1d;

    /// <summary>Highest acceptable ratio of one region at one level.</summary>
    public const double MaxRatio = 1.5d;

    /// <summary>How many levels above the surface of the same tile a monster below is (ADR-227 D9).</summary>
    public const int LevelOffset = 10;

    private const ulong Seed = 1337UL;

    // Chunks sampled around each ring, and across it.
    private const int AroundRing = 900;
    private const int AcrossRing = 3;

    private static readonly int[] s_levels = [18, 34, 56, 76];
    private static readonly BiomeKind[] s_regions =
        [BiomeKind.GlowcapForest, BiomeKind.SunlessShore, BiomeKind.CrystalForest, BiomeKind.SeaOfFire];

    /// <summary>Measures every region for a hero fitting each tier of the ground.</summary>
    public static IReadOnlyList<BelowRow> Measure(BalanceContent content, BalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        VeinField surface = new(content, profile);
        Dictionary<MapPropKind, (double Seconds, double Value)> worth = Worth(content, profile);
        UnderworldWorldGenerator generator = new(new ProceduralWorldGenerator(Seed));
        List<BelowRow> rows = [];
        foreach (int level in s_levels)
        {
            double above = SurfaceValue(content, surface, level);
            Dictionary<BiomeKind, (double Seconds, double Value)> found = Survey(content, generator, worth, level - LevelOffset);
            foreach (BiomeKind region in s_regions)
            {
                (double seconds, double value) = found.GetValueOrDefault(region);
                rows.Add(new BelowRow(region, level, seconds <= 0d ? 0d : profile.BelowPace * value * 3600d / seconds, above));
            }
        }

        return rows;
    }

    /// <summary>Flags every region and level outside the accepted ratios, and an average outside its own.</summary>
    public static void Check(IReadOnlyList<BelowRow> rows, List<Violation> violations)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(violations);
        foreach (BelowRow row in rows.Where(r => r.Ratio is < MinRatio or > MaxRatio))
        {
            violations.Add(new Violation(
                Severity.Critical,
                "below-gathering",
                string.Create(CultureInfo.InvariantCulture, $"{row.Region} at level {row.Level}"),
                string.Create(CultureInfo.InvariantCulture, $"an hour below is worth {row.Ratio:0.00} hours on the surface, wanted {MinRatio:0.0} to {MaxRatio:0.0}")));
        }

        double mean = rows.Count == 0 ? 0d : rows.Average(r => r.Ratio);
        if (mean is < MinMean or > MaxMean)
        {
            violations.Add(new Violation(
                Severity.Critical,
                "below-gathering",
                "all regions and levels",
                string.Create(CultureInfo.InvariantCulture, $"an hour below is worth {mean:0.00} hours on the surface on average, wanted {MinMean:0.0} to {MaxMean:0.0}")));
        }
    }

    // The time one prop takes and the sale value of what it gives, its chance yield counted at its chance.
    private static Dictionary<MapPropKind, (double Seconds, double Value)> Worth(BalanceContent content, BalanceProfile profile)
    {
        Dictionary<MapPropKind, (double Seconds, double Value)> worth = [];
        foreach (VeinRate rate in profile.Veins.Concat(profile.BelowVeins))
        {
            if (MapProp.CategoryOf(rate.Prop) != PropCategory.Mineral && !profile.BelowVeins.Contains(rate))
            {
                continue;
            }

            if (!content.Harvest.TryGet(rate.Prop, out PropHarvestRule rule))
            {
                throw new InvalidDataException($"props.json has no harvest entry for '{rate.Prop}'.");
            }

            worth[rate.Prop] = (3600d / rate.VeinsPerHour, Price(content, rule.ItemCode) * rule.Quantity);
        }

        return worth;
    }

    private static double Price(BalanceContent content, string code) =>
        content.Economy.Prices.GetSellPrice(content.Economy.Items.ResolveId(code));

    private static double SurfaceValue(BalanceContent content, VeinField veins, int level) =>
        veins.Veins.Where(v => v.IsMineral && v.MinLevel <= level)
            .OrderByDescending(v => v.MinLevel)
            .Take(2)
            .Average(v => v.PerHour * Price(content, v.Ore));

    private static Dictionary<BiomeKind, (double Seconds, double Value)> Survey(
        BalanceContent content, UnderworldWorldGenerator generator,
        Dictionary<MapPropKind, (double Seconds, double Value)> worth, int surfaceLevel)
    {
        float tileSize = generator.Settings.TileSize;
        float distance = 0f;
        while (content.Scaling.LevelAt(distance, out _) < surfaceLevel)
        {
            distance += 16f * tileSize;
        }

        float radius = distance / tileSize / Chunk2D.Size;
        Dictionary<BiomeKind, (double Seconds, double Value)> found = [];
        Chunk2D chunk = new(0, 0);
        for (int across = 0; across < AcrossRing; across++)
        {
            for (int around = 0; around < AroundRing; around++)
            {
                double angle = Math.Tau * around / AroundRing;
                double r = radius + (across * 2);
                generator.PopulateChunk(chunk, (int)Math.Round(r * Math.Cos(angle)), (int)Math.Round(r * Math.Sin(angle)));
                foreach (MapProp prop in chunk.Props)
                {
                    // Coal sells for nothing, so a hero walks past it as past a stone.
                    if (!worth.TryGetValue(prop.Type, out (double Seconds, double Value) vein) || vein.Value <= 0d)
                    {
                        continue;
                    }

                    BiomeKind region = chunk.GetTile(
                        (int)Math.Floor(prop.WorldPosition.X / tileSize) - (chunk.ChunkX * Chunk2D.Size),
                        (int)Math.Floor(prop.WorldPosition.Y / tileSize) - (chunk.ChunkY * Chunk2D.Size)).Biome;
                    (double seconds, double value) = found.GetValueOrDefault(region);
                    found[region] = (seconds + vein.Seconds, value + vein.Value);
                }
            }
        }

        return found;
    }
}
