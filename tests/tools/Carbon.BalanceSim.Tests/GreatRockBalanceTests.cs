// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>ADR-228 D3: a great rock stays a small surprise beside the ore.</summary>
public sealed class GreatRockBalanceTests
{
    private static readonly BalanceContent s_content = BalanceContent.LoadFromDirectory(BalanceContent.FindConfigDirectory(AppContext.BaseDirectory));

    [Fact]
    public void ShippedRocks_AreWorthLessThanTwoOreVeins_AndGiveUnderOneGemAnHour()
    {
        IReadOnlyList<GreatRockRow> rows = GreatRockRewardModel.Measure(s_content, new BalanceProfile());

        rows.Should().HaveCount(3);
        rows.Should().AllSatisfy(row =>
        {
            row.TableWorth.Should().BePositive().And.BeLessThan(row.TwoOreRolls);
            row.GemsPerHour.Should().BePositive().And.BeLessThan(GreatRockRewardModel.GemLimit);
        });
    }

    [Theory]
    [InlineData(99d, 0.99d, 0)]
    [InlineData(100d, 0.99d, 1)]
    [InlineData(99d, 1d, 1)]
    public void Check_ARockAsGoodAsTwoVeinsOrAGemAnHour_IsCritical(double worth, double gems, int flagged)
    {
        List<Violation> violations = [];

        GreatRockRewardModel.Check([new GreatRockRow(0, worth, 100d, 8d, gems)], violations);

        violations.Should().HaveCount(flagged);
    }
}
