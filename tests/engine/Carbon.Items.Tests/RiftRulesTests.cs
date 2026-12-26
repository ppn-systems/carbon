// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The fixed rules of party rifts.</summary>
public sealed class RiftRulesTests
{
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(2, 0, false)]
    [InlineData(4, 3, true)]
    [InlineData(5, 3, false)]
    [InlineData(RiftRules.MaxTier, RiftRules.MaxTier - 1, true)]
    [InlineData(RiftRules.MaxTier + 1, RiftRules.MaxTier, false)]
    public void ATier_IsOpenOneAboveTheBestCleared(int tier, int best, bool open) =>
        RiftRules.IsOpenTo(tier, best).Should().Be(open);
}
