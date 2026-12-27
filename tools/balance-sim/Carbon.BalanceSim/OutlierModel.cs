// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>Monsters that take far longer or shorter to kill than the others of their stage.</summary>
internal static class OutlierModel
{
    /// <summary>TTK above this multiple of the stage's median is an outlier (and below its inverse).</summary>
    public const double Ratio = 2.5d;

    /// <summary>One row per monster alive in the middle of each gear tier's band.</summary>
    public static IReadOnlyList<OutlierRow> Measure(BalanceContent content, CombatModel combat, SimulationResult run, GearLadder ladder)
    {
        List<OutlierRow> rows = [];
        MonsterCatalog catalog = content.Creatures.Catalog;
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            int level = Math.Min(run.Profile.TargetLevel, (ladder.RequiredLevel[tier] + Math.Min(99, ladder.BandEnd(tier))) / 2);
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            List<(string Biome, MonsterDefinition Def, double Ttk, double Ttd)> fights = [];
            foreach (SpawnTable table in content.Creatures.Spawning.SpawnTables)
            {
                foreach (SpawnTableEntry entry in table.Entries)
                {
                    MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(entry.Monster));
                    if (def.IsSpawnableAt(level))
                    {
                        ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
                        fights.Add((table.Biome.ToString(), def, combat.TimeToKill(hero, in stats, def, in monster), combat.TimeToDie(def, in monster, MonsterRank.Normal, in stats)));
                    }
                }
            }

            if (fights.Count == 0)
            {
                continue;
            }

            double[] sorted = [.. fights.Select(f => f.Ttk).Distinct().Order()];
            double median = sorted[sorted.Length / 2];
            foreach (IGrouping<string, (string Biome, MonsterDefinition Def, double Ttk, double Ttd)> monster in fights.GroupBy(f => f.Def.Id).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                (string _, MonsterDefinition def, double ttk, double ttd) = monster.First();
                rows.Add(new OutlierRow(level, def.Id, string.Join(' ', monster.Select(m => m.Biome)), ttk, ttd, ttk / median));
            }
        }

        return rows;
    }

    /// <summary>Flags the outliers.</summary>
    public static void Check(IReadOnlyList<OutlierRow> outliers, List<Violation> violations)
    {
        foreach (OutlierRow row in outliers)
        {
            if (row.Ratio > Ratio || row.Ratio < 1d / Ratio)
            {
                violations.Add(new Violation(Severity.Warning, "ttk-outlier", Invariant($"{row.Monster} @ S{row.Level}"), Invariant($"TTK {row.TimeToKill:0.0} s = {row.Ratio:0.00}× the stage median ({row.Biomes})")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
