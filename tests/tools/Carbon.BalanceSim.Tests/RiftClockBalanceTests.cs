// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>A party's fighting leaves time to spare on every tier; beginners also finish with their deaths.</summary>
public sealed class RiftClockBalanceTests
{
    [Theory]
    [InlineData(1, 100d, 900d, false)]
    [InlineData(1, 100d, 901d, true)]
    [InlineData(2, 100d, 3000d, false)]
    [InlineData(20, 855d, 3000d, false)]
    [InlineData(20, 856d, 3000d, true)]
    public void Check_ClockTooShort_IsCritical(int tier, double fighting, double withDeaths, bool flagged)
    {
        RiftRow row = new(tier, 2, 10, 1000L, 1000d, RiftModifier.Swift, RiftModifier.Swarming, fighting, withDeaths, 900);
        List<Violation> violations = [];

        RiftRewardModel.Check([row], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }

    [Theory]
    [InlineData(1, "1 member(s)")]
    [InlineData(2, "2 member(s)")]
    public void Check_ClockTooShort_NamesHowManyFight(int members, string named)
    {
        RiftRow row = new(1, members, 10, 1000L, 1000d, RiftModifier.Swift, RiftModifier.Swarming, 100d, 901d, 900);
        List<Violation> violations = [];

        RiftRewardModel.Check([row], violations);

        violations.Should().ContainSingle(v => v.Kind == "rift-clock").Which.Detail.Should().Contain(named);
    }

    [Fact]
    public void TheShippedClock_IsTheOneTheClientShows() =>
        EditedConfig.Load("rift.json", _ => { }).Economy.Rift!.RunSeconds.Should().Be(RiftRules.ClockMinutes * 60);

    [Fact]
    public void Analyze_EveryTier_IsMeasuredForOneAndForTwo()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(EditedConfig.Load("rift.json", _ => { }), BalanceProfile.Fast);

        data.Rifts.Where(r => r.Members == 1).Should().HaveCount(RiftRules.MaxTier);
        data.Rifts.Where(r => r.Members == 2).Should().HaveCount(RiftRules.MaxTier);
    }

    [Fact]
    public void Analyze_RiftTableWithAShorterClock_FlagsTheClock()
    {
        BalanceContent content = EditedConfig.Load("rift.json", table => table["runSeconds"] = 700);

        BalanceReportData data = BalanceAnalysis.Analyze(content, BalanceProfile.Fast);

        data.Critical.Where(v => v.Kind == "rift-clock").Should().NotBeEmpty();
    }
}
