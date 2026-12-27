// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Adventures.Rifts;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>ADR-120 D6: the shards of a paid rift run stay a small part of its pay.</summary>
public sealed class RiftShardBalanceTests
{
    [Theory]
    [InlineData(600d, false)]
    [InlineData(601d, true)]
    public void Check_ShardsSellingForOverSixtyPercentOfTheGold_IsCritical(double shardValue, bool flagged)
    {
        RiftRow row = new(1, 1, 10, 1000L, 1000d, RiftModifier.Swift, RiftModifier.Swarming, 100d, 100d, 900) { ShardValue = shardValue };
        List<Violation> violations = [];

        RiftRewardModel.Check([row], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
    }
}
