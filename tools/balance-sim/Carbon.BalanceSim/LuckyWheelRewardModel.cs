// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Items.LuckyWheel;

namespace Carbon.BalanceSim;

/// <summary>
/// The lucky wheel (ADR-082). No shop sells a ticket, so its stake is the gold a bounty contract pays when it rolls gold
/// instead of the ticket, under the cap of the band's stage. The prizes do not scale with the stage, so a spin above its
/// stake is critical from <see cref="EnforcedStage"/> up and a warning below. Diamonds have no gold price and count for
/// nothing on either side.
/// </summary>
internal static class LuckyWheelRewardModel
{
    /// <summary>First stage at which a band's wheel above its stake fails the run.</summary>
    public const int EnforcedStage = 35;

    public static IReadOnlyList<LuckyWheelRow> Measure(GameEconomy economy, SimulationResult run)
    {
        ArgumentNullException.ThrowIfNull(economy);
        if (economy.LuckyWheelOdds is not { IsConfigured: true } odds)
        {
            return [];
        }

        double value = 0d;
        for (int i = 0; i < economy.ItemRules.LuckyWheel.Wedges.Length; i++)
        {
            LuckyWheelWedge wedge = economy.ItemRules.LuckyWheel.Wedges[i];
            double worth = wedge.RewardKind == LuckyWheelRewardKind.Item
                ? economy.Prices.GetMaxSellPrice(wedge.ItemId) * (double)wedge.Amount
                : wedge.RewardKind == LuckyWheelRewardKind.Gold ? wedge.Amount : 0d;
            value += worth * odds.GetWeight(i) / odds.TotalWeight;
        }

        List<LuckyWheelRow> rows = [];
        foreach ((int min, int max, int level, _) in IncomeSourceRow.Bands(run))
        {
            rows.Add(new LuckyWheelRow(min, max, value, Stake(economy, level)));
        }

        return rows;
    }

    public static void Check(IReadOnlyList<LuckyWheelRow> rows, List<Violation> violations)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (LuckyWheelRow row in rows)
        {
            if (row.ExpectedValue > row.Stake)
            {
                violations.Add(new Violation(
                    row.MinLevel >= EnforcedStage ? Severity.Critical : Severity.Warning,
                    "wheel-stake",
                    string.Create(CultureInfo.InvariantCulture, $"lucky wheel {row.MinLevel}-{row.MaxLevel}"),
                    string.Create(CultureInfo.InvariantCulture, $"a spin is worth {row.ExpectedValue:N0} gold, above its stake of {row.Stake:N0}")));
            }
        }
    }

    // The bounty gold one spin's tickets are rolled in place of, for a hero of the stage.
    private static double Stake(GameEconomy economy, int stage)
    {
        double gold = 0d;
        double tickets = 0d;
        long cap = economy.Config.Bounty.GetGoldCap(stage);
        for (int slot = 0; slot < BountyTierCatalog.TierCount; slot++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(slot);
            double chance = spec.TicketChancePercent / 100d;
            gold += chance * BountyRewardModel.MeanCapped(spec.MinGold, spec.MaxGold, cap);
            tickets += chance * (spec.MinTickets + spec.MaxTickets) * 0.5d;
        }

        return tickets <= 0d ? 0d : gold / tickets * economy.ItemRules.LuckyWheel.SingleSpinCost;
    }
}

/// <summary>One spin of the lucky wheel for the stages of one gold band.</summary>
/// <param name="MinLevel">First stage of the band.</param>
/// <param name="MaxLevel">Last stage of the band.</param>
/// <param name="ExpectedValue">Mean gold and sale value of its prize.</param>
/// <param name="Stake">Bounty gold given up for its tickets.</param>
internal sealed record LuckyWheelRow(int MinLevel, int MaxLevel, double ExpectedValue, double Stake);
