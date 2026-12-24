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
/// instead of the ticket. Diamonds have no gold price and count for nothing on either side.
/// </summary>
internal static class LuckyWheelRewardModel
{
    public static LuckyWheelRow? Measure(GameEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        if (economy.LuckyWheelOdds is not { IsConfigured: true } odds)
        {
            return null;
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

        double gold = 0d;
        double tickets = 0d;
        for (int slot = 0; slot < BountyTierCatalog.TierCount; slot++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(slot);
            double chance = spec.TicketChancePercent / 100d;
            gold += chance * (spec.MinGold + spec.MaxGold) * 0.5d;
            tickets += chance * (spec.MinTickets + spec.MaxTickets) * 0.5d;
        }

        return new LuckyWheelRow(value, tickets <= 0d ? 0d : gold / tickets * economy.ItemRules.LuckyWheel.SingleSpinCost);
    }

    public static void Check(LuckyWheelRow? row, List<Violation> violations)
    {
        if (row is not null && row.ExpectedValue > row.Stake)
        {
            violations.Add(new Violation(
                Severity.Critical,
                "wheel-stake",
                "lucky wheel",
                string.Create(CultureInfo.InvariantCulture, $"a spin is worth {row.ExpectedValue:N0} gold, above its stake of {row.Stake:N0}")));
        }
    }
}

/// <summary>One spin of the lucky wheel.</summary>
/// <param name="ExpectedValue">Mean gold and sale value of its prize.</param>
/// <param name="Stake">Bounty gold given up for its tickets.</param>
internal sealed record LuckyWheelRow(double ExpectedValue, double Stake);
