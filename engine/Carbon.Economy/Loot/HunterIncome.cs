// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Economy.Config.Modeling;

namespace Carbon.Economy.Loot;

/// <summary>What an engaged player earns by hunting normal monsters; rewards and balance are measured against it (ADR-081).</summary>
public sealed class HunterIncome
{
    private readonly LootCatalog _loot;
    private readonly EconomyConfig _config;

    /// <summary>Creates the estimate over the loaded loot tables and tunables.</summary>
    public HunterIncome(LootCatalog loot, EconomyConfig config)
    {
        ArgumentNullException.ThrowIfNull(loot);
        ArgumentNullException.ThrowIfNull(config);
        _loot = loot;
        _config = config;
    }

    /// <summary>
    /// Estimates the expected normal-monster kill gold per hour averaged across <c>[<paramref name="minLevel"/>, <paramref name="maxLevel"/>]</c>,
    /// deriving per-level kill cadence from <see cref="EconomyConfig.PlayerModel"/> stage strike counts (<c>2700 / ((strikesPerKill * 0.5) + 18)</c>)
    /// or falling back to <see cref="DesignTargets.KillsPerHour"/> when no stage covers the level.
    /// </summary>
    /// <param name="minLevel">Inclusive lowest monster stage in the band.</param>
    /// <param name="maxLevel">Inclusive highest monster stage in the band.</param>
    /// <returns>Expected normal-monster kill gold per hour across the band.</returns>
    public double GoldPerHour(int minLevel, int maxLevel)
    {
        int low = Math.Clamp(minLevel, 1, _config.MaxLevel);
        int high = Math.Clamp(Math.Max(minLevel, maxLevel), low, _config.MaxLevel);
        double totalGoldPerHour = 0d;
        int sampledLevels = 0;

        for (int level = low; level <= high; level++)
        {
            double tableGoldSum = 0d;
            int tableCount = 0;
            LootContext context = new(level, level);
            foreach (LootTable table in _loot.All)
            {
                if (table.Kind == LootSourceKind.Monster &&
                    !table.IsElite &&
                    !table.IsBoss &&
                    !table.IsUnderworld &&
                    table.MinLevel <= level &&
                    level <= table.MaxLevel &&
                    table.GetGoldMean(level) > 0)
                {
                    tableGoldSum += table.ExpectedGoldPerKill(in context);
                    tableCount++;
                }
            }

            if (tableCount == 0)
            {
                continue;
            }

            totalGoldPerHour += tableGoldSum / tableCount * this.KillsPerHour(level);
            sampledLevels++;
        }

        return sampledLevels > 0 ? totalGoldPerHour / sampledLevels : 0d;
    }

    private double KillsPerHour(int level) =>
        _config.PlayerModel.StageFor(level) is PlayerStage stage
            ? 2700d / ((stage.StrikesPerKill * 0.5d) + 18d)
            : _config.DesignTargets.KillsPerHour;
}
