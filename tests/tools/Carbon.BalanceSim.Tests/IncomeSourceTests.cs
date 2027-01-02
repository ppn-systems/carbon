// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The income sources other than hunting and their limits.</summary>
public sealed class IncomeSourceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void ShippedConfig_MeasuresEverySource_AndWhatATicketIsWorth()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        data.Income.Select(r => r.Source).Distinct().Should().BeEquivalentTo("quests", "treasure maps", "fishing", "bounties", "mining with charges");
        data.Income.Should().OnlyContain(r => r.GoldPerHour > 0d && r.Hunting > 0d);
        data.TicketValue.Should().BeGreaterThan(0d);
    }

    // ADR-228: a charge spares the swinging, and what it finds must still not beat hunting by more than the limit.
    [Fact]
    public void ChargeMining_EarnsWithinTheLimitOfARepeatableSource_ByTheBestChargeForAVein()
    {
        ProgressionSimulator simulator = new(s_content.Value, BalanceProfile.Fast);
        IReadOnlyList<IncomeSourceRow> rows = ChargeMiningModel.Measure(s_content.Value, BalanceProfile.Fast, simulator.Run());
        List<Violation> violations = [];
        IncomeSourceRow.Check(rows, violations);

        rows.Should().NotBeEmpty().And.OnlyContain(r => r.Repeatable && r.GoldPerHour > 0d && r.Basis.Contains("_charge on "));
        violations.Should().BeEmpty();
    }

    [Fact]
    public void BountyRewardModel_CountsTicketsOnTopOfTheGold_AtEveryStage()
    {
        BalanceContent content = s_content.Value;
        ProgressionSimulator simulator = new(content, BalanceProfile.Fast);
        SimulationResult run = simulator.Run();

        IReadOnlyList<IncomeSourceRow> worthless = BountyRewardModel.Measure(content, BalanceProfile.Fast, simulator.Combat, run, ticketValue: 0d);
        IReadOnlyList<IncomeSourceRow> worthMuch = BountyRewardModel.Measure(content, BalanceProfile.Fast, simulator.Combat, run, ticketValue: 10_000d);

        worthless.Should().NotBeEmpty().And.OnlyContain(r => r.GoldPerHour > 0d, "the gold is counted without any ticket");
        worthMuch.Zip(worthless).Should().OnlyContain(pair => pair.First.GoldPerHour > pair.Second.GoldPerHour);
    }

    [Theory]
    [InlineData(150, true, false)]
    [InlineData(151, true, true)]
    [InlineData(900, false, false)]
    public void Check_FlagsOnlyARepeatableSourceAboveTheLimit(int goldPerHour, bool repeatable, bool flagged)
    {
        List<Violation> violations = [];

        IncomeSourceRow.Check([new IncomeSourceRow("source", 1, 7, goldPerHour, 100d, repeatable, string.Empty)], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }

    [Fact]
    public void FishingRewardModel_MatchesEachBandToItsRod_AndScalesAcrossBands()
    {
        BalanceContent content = s_content.Value;
        SimulationResult run = new ProgressionSimulator(content, BalanceProfile.Fast).Run();

        IReadOnlyList<IncomeSourceRow> rows = FishingRewardModel.Measure(content.Economy, run);

        rows.Select(r => r.Basis.Split(',')[0]).Should().Equal(
            "wood_rod", "iron_rod", "crystal_rod", "silverthorn_rod", "emberite_rod", "starfall_rod");
        rows[0].GoldPerHour.Should().BeLessThan(rows[^1].GoldPerHour);
        rows.Should().OnlyContain(r => r.GoldPerHour / r.Hunting >= 0.18d);
    }
}
