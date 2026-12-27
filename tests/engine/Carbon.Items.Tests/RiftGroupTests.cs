// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Rift;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Whose rift it is (ADR-189 D4): a party's, or one character's.</summary>
public sealed class RiftGroupTests
{
    private static readonly Guid s_hero = new("11111111-1111-1111-1111-111111111111");

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void InAParty_OnlyItsLeaderMayOpen(bool inParty, bool leads, bool may) =>
        RiftGroup.MayOpen(inParty, leads).Should().Be(may);

    [Theory]
    [InlineData(null, 1, true)]
    [InlineData(7L, 1, true)]
    [InlineData(7L, 2, false)]
    [InlineData(7L, 4, false)]
    public void Whoever_IsAskedAlone_HasAGroupOfTheirOwn(long? party, int asked, bool ofOne)
    {
        RiftGroup group = RiftGroup.For(s_hero, party, asked);

        group.IsOfOne.Should().Be(ofOne);
        group.Should().Be(ofOne ? RiftGroup.OfOne(s_hero) : RiftGroup.OfParty(party!.Value));
        group.TryGetParty(out long of).Should().Be(!ofOne);
        of.Should().Be(ofOne ? 0L : party!.Value);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(7L, true)]
    [InlineData(8L, true)]
    public void AGroupOfOne_IsOfItsCharacter_WhateverPartyTheyAreIn(long? party, bool included)
    {
        RiftGroup.OfOne(s_hero).Includes(s_hero, party).Should().Be(included);
        RiftGroup.OfOne(s_hero).Includes(Guid.Empty, party).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(7L, true)]
    [InlineData(8L, false)]
    public void APartysGroup_IsOfWhoeverIsInTheParty(long? party, bool included) =>
        RiftGroup.OfParty(7L).Includes(s_hero, party).Should().Be(included);

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(null, 7L, true)]
    [InlineData(7L, 7L, false)]
    [InlineData(7L, 8L, true)]
    [InlineData(7L, null, false)]
    public void HasJoinedAParty_OnlyWhereAnotherPartyIsThere(long? atOpening, long? now, bool joined) =>
        RiftGroup.HasJoinedAParty(atOpening, now).Should().Be(joined);
}
