// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

public sealed class BestiaryTiersTests
{
    [Theory]
    [InlineData(0U, false, false, false, false)]
    [InlineData(4U, false, false, false, false)]
    [InlineData(5U, false, true, false, false)]
    [InlineData(9U, false, true, false, false)]
    [InlineData(10U, false, true, true, true)]
    [InlineData(11U, false, true, true, false)]
    [InlineData(0U, true, false, false, false)]
    [InlineData(1U, true, true, true, true)]
    [InlineData(2U, true, true, true, false)]
    [InlineData(10U, true, true, true, true)]
    public void Tiers_FollowTheKills_AndOneKillOfABossOpensAll(uint kills, bool isBoss, bool values, bool drops, bool announces)
    {
        BestiaryTiers.KnowsValues(kills, isBoss).Should().Be(values);
        BestiaryTiers.KnowsDrops(kills, isBoss).Should().Be(drops);
        BestiaryTiers.AnnouncesDrops(kills, isBoss).Should().Be(announces);
    }
}
