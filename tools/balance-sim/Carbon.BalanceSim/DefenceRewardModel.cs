// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Economy;
using Carbon.Economy.Loot;

namespace Carbon.BalanceSim;

/// <summary>
/// The reward of a won base defence battle against the hunting it stands for (ADR-096 D6): the expected gold and the
/// sale value of the expected materials of the <c>defence_reward</c> table, next to 20 minutes of the run's income at
/// the same stages.
/// </summary>
internal static class DefenceRewardModel
{
    private const string TableId = "defence_reward";
    private const double HuntingHours = 20d / 60d;

    /// <summary>Measures one row per gold band of the run.</summary>
    public static IReadOnlyList<DefenceRewardRow> Measure(GameEconomy economy, SimulationResult run)
    {
        ArgumentNullException.ThrowIfNull(economy);
        ArgumentNullException.ThrowIfNull(run);
        List<DefenceRewardRow> rows = [];
        if (!economy.Loot.TryGet(TableId, out LootTable? table))
        {
            return rows;
        }

        foreach (GoldBandRow band in run.GoldBands)
        {
            if (band.HuntingPlayHours <= 0d)
            {
                continue;
            }

            int level = (band.MinLevel + band.MaxLevel) / 2;
            LootContext context = new(level, level, IsElite: true);
            double gold = table.ExpectedGoldPerKill(in context);
            double materials = 0d;
            foreach (LootEntry entry in table.Guaranteed)
            {
                materials += entry.AllowsLevel(level) ? Value(economy, in entry) : 0d;
            }

            double total = table.NothingWeight;
            double weighted = 0d;
            foreach (LootEntry entry in table.Weighted)
            {
                if (entry.AllowsLevel(level))
                {
                    total += entry.Weight;
                    weighted += entry.Weight * Value(economy, in entry);
                }
            }

            materials += total <= 0d ? 0d : table.Rolls * weighted / total;
            rows.Add(new DefenceRewardRow(band.MinLevel, band.MaxLevel, gold, materials, band.Faucets / band.HuntingPlayHours * HuntingHours));
        }

        return rows;
    }

    private static double Value(GameEconomy economy, in LootEntry entry) =>
        (entry.Min + entry.Max) * 0.5d * economy.Prices.GetSellPrice(entry.ItemId);
}
