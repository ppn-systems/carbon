// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy;
using Carbon.Items.Definitions;
using Carbon.Progression.Quests;

namespace Carbon.BalanceSim;

/// <summary>
/// The quest chain (ADR-107): its gold and the sale value of its items against the run's hunting income up to the
/// level its last level goal asks for. Each quest pays once, so it is reported and never limited.
/// </summary>
internal static class QuestRewardModel
{
    public static IReadOnlyList<IncomeSourceRow> Measure(GameEconomy economy, QuestCatalog quests, SimulationResult run)
    {
        ArgumentNullException.ThrowIfNull(economy);
        double value = 0d;
        int level = 1;
        for (int i = 0; i < quests.Count; i++)
        {
            QuestDefinition quest = quests[i];
            value += quest.Gold;
            foreach (QuestRewardItem reward in quest.Items)
            {
                if (economy.Items.TryGetByCode(reward.Item, out ItemCatalogEntry? item))
                {
                    value += economy.Prices.GetMaxSellPrice(item.Id) * reward.Count;
                }
            }

            level = quest.Kind == QuestGoalKind.Realm ? Math.Max(level, quest.Count) : level;
        }

        double hours = run.Levels.FirstOrDefault(l => l.Level == level)?.HoursAtReach ?? 0d;
        double faucets = 0d;
        double seen = 0d;
        foreach (GoldBandRow band in run.GoldBands.Where(b => b.Hours > 0d))
        {
            double share = Math.Clamp((hours - seen) / band.Hours, 0d, 1d);
            faucets += band.Faucets * share;
            seen += band.Hours * share;
        }

        return hours <= 0d
            ? []
            : [new IncomeSourceRow("quests", 1, level, value / hours, faucets / hours, Repeatable: false, FormattableString.Invariant($"{quests.Count} quests, {value:N0} gold once, over {hours:0.0} h"))];
    }
}
