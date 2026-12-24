// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Economy;
using Carbon.Economy.WorldBoss;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>The world boss (ADR-102 D6): the mean share at a stage against 15 minutes of hunting there.</summary>
internal static class WorldBossRewardModel
{
    /// <summary>Hours of hunting a share should be worth.</summary>
    public const double HuntingHours = 0.25d;

    /// <summary>A share may differ from the hunting value by this share either way.</summary>
    public const double Tolerance = 0.15d;

    private const int Rolls = 20_000;

    private static readonly int[] s_stages = [10, 40, 100];

    /// <summary>One row per measured stage; the mean over every species.</summary>
    public static IReadOnlyList<WorldBossRow> Measure(GameEconomy economy)
    {
        if (economy.WorldBoss is not { } table)
        {
            return [];
        }

        DeterministicRandom random = new(102UL);
        List<WorldBossRow> rows = new(s_stages.Length);
        foreach (int stage in s_stages)
        {
            double perHour = economy.EstimateBandKillGoldPerHour(stage, stage);
            double gold = 0d;
            double items = 0d;
            for (int i = 0; i < Rolls; i++)
            {
                WorldBossReward reward = table.Roll(
                    i % table.Settings.Species.Count, stage, perHour * table.Settings.RewardHuntingHours, economy.Prices, ref random);
                gold += reward.Gold;
                items += reward.MaterialCount == 0 ? 0d : economy.Prices.GetSellPrice(reward.MaterialId) * (double)reward.MaterialCount;
                items += reward.BossMaterialId == 0U ? 0d : economy.Prices.GetSellPrice(reward.BossMaterialId);
                items += reward.SignatureId == 0U ? 0d : economy.Prices.GetSellPrice(reward.SignatureId);
            }

            rows.Add(new WorldBossRow(stage, gold / Rolls, items / Rolls, perHour * HuntingHours));
        }

        return rows;
    }

    /// <summary>Flags a stage whose share is off target.</summary>
    public static void Check(IReadOnlyList<WorldBossRow> rows, List<Violation> violations)
    {
        foreach (WorldBossRow row in rows)
        {
            if (row.Ratio < 1d - Tolerance || row.Ratio > 1d + Tolerance)
            {
                violations.Add(new Violation(
                    Severity.Critical,
                    "world-boss-reward",
                    string.Create(CultureInfo.InvariantCulture, $"stage {row.Stage}"),
                    string.Create(CultureInfo.InvariantCulture, $"a share is {row.Ratio:P0} of 15 min of hunting ({row.Hunting:N0} gold)")));
            }
        }
    }
}

/// <summary>One measured stage.</summary>
/// <param name="Stage">Player stage.</param>
/// <param name="Gold">Mean gold of a share.</param>
/// <param name="ItemValue">Mean vendor value of its materials.</param>
/// <param name="Hunting">Kill gold of 15 minutes there.</param>
internal sealed record WorldBossRow(int Stage, double Gold, double ItemValue, double Hunting)
{
    /// <summary>Gets the share over the hunting value.</summary>
    public double Ratio => this.Hunting <= 0d ? 0d : (this.Gold + this.ItemValue) / this.Hunting;
}
