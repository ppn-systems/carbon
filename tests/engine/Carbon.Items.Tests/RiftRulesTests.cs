// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The fixed rules of rifts.</summary>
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

    [Theory]
    [InlineData(1, 0.8f, 0.55f)]
    [InlineData(2, 1.6f, 1f)]
    [InlineData(3, 2.2f, 1f)]
    [InlineData(4, 2.8f, 1f)]
    public void Monsters_AreScaledForOne_AndKeepTheirFiguresForTwoToFour(int members, float health, float damage)
    {
        RiftRules.HealthFor(members).Should().BeApproximately(health, 0.001f);
        RiftRules.DamageFor(members).Should().Be(damage);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    public void WhoeverWasAskedAlone_GoesAlone_AndALeaderIsNeverSentInAlone(int asked, int needed) =>
        RiftRules.AgreedNeeded(asked).Should().Be(needed);
}
