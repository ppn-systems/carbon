// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>The way from a power's realm to the next one.</summary>
public sealed class PowerRealmProgressTests
{
    private static readonly PowerRealmConfig s_realms = ProgressionConfig.LoadShippedDefaults().PowerRealms;

    [Theory]
    [InlineData(0UL, 1, 2, 0f)]
    [InlineData(5_000UL, 1, 2, 0.5f)]
    [InlineData(10_000UL, 2, 3, 0f)]
    [InlineData(30_000UL, 2, 3, 0.5f)]
    public void ProgressOf_IsTheShareOfTheWayToTheNextRealm(ulong power, byte current, byte next, float share)
    {
        PowerRealmProgress way = s_realms.ProgressOf(power);

        way.Current.Tier.Should().Be(current);
        way.Next!.Tier.Should().Be(next);
        way.Share.Should().BeApproximately(share, 0.0001f);
    }

    [Theory]
    [InlineData(200_000_000_000UL)]
    [InlineData(ulong.MaxValue)]
    public void ProgressOf_InTheLastRealm_HasNoNextAndIsFull(ulong power)
    {
        PowerRealmProgress way = s_realms.ProgressOf(power);

        way.Current.Tier.Should().Be(12);
        way.Next.Should().BeNull();
        way.Share.Should().Be(1f);
    }
}
