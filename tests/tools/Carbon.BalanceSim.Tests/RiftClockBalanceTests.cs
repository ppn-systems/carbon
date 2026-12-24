// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>A party, deaths included, ends a rift run with time to spare on every tier.</summary>
public sealed class RiftClockBalanceTests
{
    [Theory]
    [InlineData(1, 855d, false)]
    [InlineData(1, 856d, true)]
    [InlineData(20, 856d, true)]
    public void Check_ClockWithDeathsLeavingUnderFivePercent_IsCritical(int tier, double seconds, bool flagged)
    {
        RiftRow row = new(tier, 10, 1000L, 1000d, RiftModifier.Swift, RiftModifier.Swarming, 100d, seconds, 900);
        List<Violation> violations = [];

        RiftRewardModel.Check([row], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }
}
