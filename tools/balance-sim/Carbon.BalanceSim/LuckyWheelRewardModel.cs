// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy;
using Carbon.Items.LuckyWheel;

namespace Carbon.BalanceSim;

/// <summary>
/// The lucky wheel (ADR-082): what a ticket is worth, which a bounty contract that brings one counts as its income
/// (ADR-224). Diamonds have no gold price and count for nothing.
/// </summary>
internal static class LuckyWheelRewardModel
{
    /// <summary>The mean gold and sale value of the spins one ticket buys, zero without a configured wheel.</summary>
    public static double SpinValue(GameEconomy economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        if (economy.LuckyWheelOdds is not { IsConfigured: true } odds)
        {
            return 0d;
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

        // A spin may cost more than one ticket.
        return value / economy.ItemRules.LuckyWheel.SingleSpinCost;
    }
}
