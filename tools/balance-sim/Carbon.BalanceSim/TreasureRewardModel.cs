// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;
using Carbon.Economy;
using Carbon.Economy.Treasure;

namespace Carbon.BalanceSim;

/// <summary>
/// Treasure maps (ADR-088): the expected treasure of the map a stage drops, times the maps an hour of the better of
/// hunting and fishing turns up. Maps another player or the wandering trader sells add no new treasure to the world.
/// </summary>
internal static class TreasureRewardModel
{
    private const int RankSamples = 1000;

    public static IReadOnlyList<IncomeSourceRow> Measure(BalanceContent content, BalanceProfile profile, CombatModel combat, SimulationResult run)
    {
        if (content.Economy.Treasure is not { } table)
        {
            return [];
        }

        double[] values = Values(content.Economy, table);
        double fishing = content.Economy.Fishing is { } water
            ? FishingRewardModel.CastsPerHour(water.Rods[^1], water.TypicalFightSeconds) * table.Settings.FishingMapChance
            : 0d;

        List<IncomeSourceRow> rows = [];
        foreach ((int min, int max, int level, double hunting) in IncomeSourceRow.Bands(run))
        {
            LevelRow[] played = [.. run.Levels.Where(l => l.Level >= min && l.Level <= max)];
            double hours = played.Sum(l => l.HoursInLevel);
            double killsPerHour = hours <= 0d ? 0d : played.Sum(l => l.Kills) / hours;
            double fromKills = (killsPerHour * EliteShare(content, profile, combat, level) * table.Settings.EliteMapChance) +
                (profile.BossAttemptsPerHour * table.Settings.BossMapChance);
            double maps = Math.Max(fromKills, fishing);
            TreasureMap map = table.MapForLevel(level);
            rows.Add(new IncomeSourceRow("treasure maps", min, max, maps * values[map.Tier - 1], hunting, Repeatable: true, FormattableString.Invariant($"{maps:0.00} maps/h x {values[map.Tier - 1]:N0} gold")));
        }

        return rows;
    }

    /// <summary>The expected worth of one treasure of each tier; a next-tier map is worth the treasure it leads to.</summary>
    public static double[] Values(GameEconomy economy, TreasureTable table)
    {
        double[] values = new double[table.Maps.Length];
        for (int i = values.Length - 1; i >= 0; i--)
        {
            TreasureMap map = table.Maps[i];
            double weights = map.Materials.Sum(m => m.Weight);
            double materials = weights <= 0d
                ? 0d
                : map.Materials.Sum(m => m.Weight / weights * (m.Min + m.Max) * 0.5d * economy.Prices.GetMaxSellPrice(m.ItemId));
            values[i] = ((map.MinGold + map.MaxGold) * 0.5d) +
                (map.MaterialRolls * materials) +
                (map.ScrollChance > 0f ? map.ScrollChance * economy.Prices.GetMaxSellPrice(map.ScrollItemId) : 0d) +
                (i + 1 < values.Length ? map.NextMapChance * values[i + 1] : 0d);
        }

        return values;
    }

    // Elite, champion and mythic kills: the ranks that can drop a map.
    private static double EliteShare(BalanceContent content, BalanceProfile profile, CombatModel combat, int level)
    {
        double Share(bool night)
        {
            int elites = 0;
            for (int i = 0; i < RankSamples; i++)
            {
                MonsterRank rank = MonsterRankPolicy.RollRank(content.Creatures.Spawning.Ranks, false, false, combat.DistanceFor(level), night, (i + 0.5f) / RankSamples);
                elites += rank is MonsterRank.Elite or MonsterRank.Champion or MonsterRank.Mythic ? 1 : 0;
            }

            return (double)elites / RankSamples;
        }

        return ((1d - profile.NightShare) * Share(false)) + (profile.NightShare * Share(true));
    }
}
