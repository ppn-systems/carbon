// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Bags;
using Carbon.Economy.Tower;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Sockets;
using Carbon.Items.Tower;

namespace Carbon.BalanceSim;

/// <summary>
/// The challenge tower (ADR-225): what every floor up to a fifth floor paid, once, against the hunting that the climb
/// there would take, and how long its boss floor lasts for the hero of its level.
/// </summary>
internal static class TowerRewardModel
{
    /// <summary>The rewards up to a floor may be worth at least this share of the hunting the climb takes.</summary>
    public const double LeastShare = 0.75d;

    /// <summary>And at most this many times.</summary>
    public const double MostShare = 2d;

    /// <summary>A boss floor may take this share of the limit for the hero of its level.</summary>
    public const double BossShare = 2d / 3d;

    /// <summary>
    /// One row per fifth floor, up to the last whose boss floor the run's hero of the last stage still clears in time.
    /// </summary>
    public static IReadOnlyList<TowerRow> Measure(
        BalanceContent content, TowerFloorClock clock, BuildSearch search, GearLadder ladder, SimulationResult run, double ticketValue)
    {
        if (content.Economy.Tower is not { } table)
        {
            return [];
        }

        CharacterLoadout last = run.Snapshots.Last(s => s is not null)!;
        List<TowerRow> rows = [];
        long gold = 0L;
        double items = 0d;
        double climb = 0d;
        for (int floor = 1; floor <= TowerRules.HighestNamedFloor; floor++)
        {
            int level = TowerRules.LevelOf(floor);
            CharacterLoadout hero = level >= run.Snapshots.Count
                ? last
                : run.Snapshots[level] ?? search.Dress(ladder.TierAt(level), level, forge: 0, enchant: false);

            double seconds = clock.Floor(hero, table, floor);
            climb += seconds + table.BreakSeconds;
            (long floorGold, double floorItems) = Pay(content, table, floor, ticketValue);
            gold += floorGold;
            items += floorItems;
            if (!TowerRules.IsBossFloor(floor))
            {
                continue;
            }

            double hunting = climb / 3600d * content.Economy.HunterIncome.GoldPerHour(level, level);
            rows.Add(new TowerRow(floor, level, gold, (long)items, climb, hunting, seconds, table.FloorSeconds, level < run.Snapshots.Count));
            if (!TowerFloorClock.IsInTime(clock.Floor(last, table, floor), table.FloorSeconds))
            {
                break;
            }
        }

        return rows;
    }

    /// <summary>What one floor pays: gold, and the vendor value of what its bags hold on the mean.</summary>
    private static (long Gold, double Items) Pay(BalanceContent content, TowerTable table, int floor, double ticketValue)
    {
        TowerPay pay = table.PayOf(floor);
        double items = 0d;
        foreach (TowerReward reward in pay.Items)
        {
            items += Mean(content, reward.ItemId, ticketValue) * reward.Count;
        }

        return (pay.Gold, items);
    }

    /// <summary>The mean value of what a bag holds: every line by its weight, a set of gems by the mean of its kinds.</summary>
    internal static double Mean(BalanceContent content, uint bagId, double ticketValue)
    {
        if (!content.Economy.Bags.TryGet(bagId, out ItemBag? bag))
        {
            return Value(content, bagId, ticketValue);
        }

        int total = bag.Contents.Sum(static line => line.Weight);
        double mean = bag.Contents.Sum(line =>
            (double)line.Weight / total * line.Items.Average(item => Value(content, item, ticketValue)) * (line.Min + line.Max) / 2d);
        return mean * bag.Picks;
    }

    // A gem is worth the rough gems it takes to cut and combine one; a ticket what a spin of the wheel is expected to give.
    private static double Value(BalanceContent content, uint item, double ticketValue)
    {
        GemCatalog gems = content.Economy.ItemRules.Gems;
        Gem gem = gems.GemOf(item);
        if (gem.IsValid)
        {
            double rough = content.Economy.Prices.GetSellPrice(gems.RoughGemItemId);
            return rough / gems.CutCount * Math.Pow(gems.CombineCount, LevelOf(content, item) - 1);
        }

        long price = content.Economy.Prices.GetSellPrice(item);
        return price > 0L ? price : ticketValue;
    }

    private static int LevelOf(BalanceContent content, uint item)
    {
        string code = content.Economy.ItemRules.Items.TryGet(item, out ItemArchetype? archetype) ? archetype.Code : string.Empty;
        return int.TryParse(code.AsSpan(code.LastIndexOf('_') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int level) ? level : 1;
    }

    /// <summary>Flags a fifth floor whose pay or whose boss floor time is off target.</summary>
    public static void Check(IReadOnlyList<TowerRow> rows, List<Violation> violations)
    {
        foreach (TowerRow row in rows)
        {
            string subject = string.Create(CultureInfo.InvariantCulture, $"floor {row.Floor}");
            if (row.Share < LeastShare || row.Share > MostShare)
            {
                violations.Add(new Violation(Severity.Critical, "tower-reward", subject, string.Create(CultureInfo.InvariantCulture, $"all rewards up to this floor are worth {row.Total:N0} gold, {row.Share:P0} of the hunting the climb takes ({row.HuntingValue:N0})")));
            }

            // Above the run's last stage its last hero stands in, who is weaker than the floor.
            if (row.HasOwnHero && row.BossFloorSeconds > row.LimitSeconds * BossShare)
            {
                violations.Add(new Violation(Severity.Critical, "tower-floor-time", subject, string.Create(CultureInfo.InvariantCulture, $"the boss floor takes {row.BossFloorSeconds:0} s of {row.LimitSeconds} s for the hero of level {row.Level}")));
            }
        }
    }
}
