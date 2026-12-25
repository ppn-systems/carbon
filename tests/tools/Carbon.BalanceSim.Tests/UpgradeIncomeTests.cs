// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>Forge and enchant hours are priced with the income the engine's balance tests use (ADR-081 D2).</summary>
public sealed class UpgradeIncomeTests
{
    [Theory]
    [InlineData(1, 1, 7)]
    [InlineData(2, 8, 19)]
    [InlineData(6, 75, 100)]
    public void Measure_Tier_DividesByTheSharedBandIncome(int tier, int firstStage, int lastStage)
    {
        BalanceContent content = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        GearLadder ladder = new(content.Economy.Items, BalanceProfile.Fast.TargetLevel, content.Economy.ItemRules.ItemSets);

        IReadOnlyList<UpgradeCostRow> rows = new UpgradeCostModel(content, BalanceProfile.Fast).Measure(ladder);

        rows[tier - 1].IncomePerHour.Should().Be(content.Economy.EstimateBandKillGoldPerHour(firstStage, lastStage));
    }
}
