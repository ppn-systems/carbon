// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Economy.Tower;
using Carbon.Items.Tower;

namespace Carbon.BalanceSim;

/// <summary>
/// The challenge tower (ADR-095 D5): a week of milestone rewards against two hours of hunting at the milestone's level, and
/// whether the boss floor of each milestone can be cleared inside its time limit.
/// </summary>
internal static class TowerRewardModel
{
    /// <summary>Hours of same-level hunting a week of rewards should be worth.</summary>
    public const double HuntingHours = 2d;

    /// <summary>A week of rewards may differ from the hunting value by this share either way.</summary>
    public const double Tolerance = 0.25d;

    /// <summary>One row per milestone; rewards add up, as a climber who reaches a milestone claims all below it.</summary>
    public static IReadOnlyList<TowerRow> Measure(BalanceContent content, TowerFloorClock clock, BuildSearch search, GearLadder ladder, SimulationResult run)
    {
        if (content.Economy.Tower is not { } table)
        {
            return [];
        }

        List<TowerRow> rows = new(TowerRules.MilestoneCount);
        long gold = 0L;
        long itemValue = 0L;
        for (int i = 0; i < TowerRules.MilestoneCount; i++)
        {
            int floor = (i + 1) * TowerRules.MilestoneFloors;
            int level = table.GetLevel(floor);
            TowerBand band = table.Bands[i];
            gold += band.Gold;
            foreach (TowerReward reward in band.Items)
            {
                itemValue += content.Economy.Prices.GetSellPrice(reward.ItemId) * reward.Count;
            }

            CharacterLoadout hero = level < run.Snapshots.Count && run.Snapshots[level] is { } snapshot
                ? snapshot
                : search.Dress(ladder.TierAt(level), level, forge: 0, enchant: false);
            double seconds = clock.BossFloor(hero, band, level);

            double hunting = HuntingHours * content.Economy.HunterIncome.GoldPerHour(level, level);
            rows.Add(new TowerRow(floor, level, gold, itemValue, hunting, seconds, table.FloorSeconds));
        }

        return rows;
    }

    /// <summary>Flags a milestone whose weekly value or boss floor time is off target.</summary>
    public static void Check(IReadOnlyList<TowerRow> rows, List<Violation> violations)
    {
        foreach (TowerRow row in rows)
        {
            string subject = string.Create(CultureInfo.InvariantCulture, $"floor {row.Floor}");
            if (row.Share < 1d - Tolerance || row.Share > 1d + Tolerance)
            {
                violations.Add(new Violation(Severity.Critical, "tower-reward", subject, string.Create(CultureInfo.InvariantCulture, $"a week up to this milestone is worth {row.Total:N0} gold, {row.Share:P0} of {HuntingHours:0} h of hunting at level {row.Level} ({row.HuntingValue:N0})")));
            }

            if (!TowerFloorClock.IsInTime(row.BossFloorSeconds, row.LimitSeconds))
            {
                violations.Add(new Violation(Severity.Critical, "tower-floor-time", subject, string.Create(CultureInfo.InvariantCulture, $"the boss floor takes {row.BossFloorSeconds:0} s, limit {row.LimitSeconds} s")));
            }
        }
    }
}
