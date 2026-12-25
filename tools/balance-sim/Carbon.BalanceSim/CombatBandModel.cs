// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>Damage and survival of the run's hero against content of its own stage, every five stages.</summary>
internal static class CombatBandModel
{
    /// <summary>One row per five stages the run reached.</summary>
    public static IReadOnlyList<CombatRow> Measure(BalanceContent content, CombatModel combat, SimulationResult run, GearLadder ladder, BuildSearch search)
    {
        List<CombatRow> rows = [];
        for (int level = 5; level <= run.Profile.TargetLevel; level += 5)
        {
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            Power power = search.Assess(hero);
            double ehp = stats.MaxHealth / Math.Max(0.01d, 1d - content.Progression.Mitigation.Physical.Evaluate(stats.Defense, level));
            rows.Add(new CombatRow(
                level,
                ladder.TierAt(level),
                run.Levels.FirstOrDefault(l => l.Level == level)?.Gear ?? string.Empty,
                stats.MaxHealth,
                ehp,
                combat.DamagePerSecond(hero, in stats, 0f),
                power));
        }

        return rows;
    }
}
