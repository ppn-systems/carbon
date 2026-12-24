// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Items;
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
        RiftRow row = new(tier, 10, 1000L, 1000d, RiftModifier.Swift, RiftModifier.Swarming, fighting, withDeaths, 900);
        List<Violation> violations = [];

        RiftRewardModel.Check([row], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }

    [Fact]
    public void Analyze_RiftTableWithAShorterClock_FlagsTheClock()
    {
        BalanceContent content = EditedConfig.Load("rift.json", table => table["runSeconds"] = 700);

        BalanceReportData data = BalanceAnalysis.Analyze(content, BalanceProfile.Fast);

        data.Critical.Where(v => v.Kind == "rift-clock").Should().NotBeEmpty();
    }
}
