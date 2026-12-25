// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class GroundDropTests
{
    private const uint Wood = 4U;
    private static readonly Guid s_owner = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid s_other = new("00000000-0000-0000-0000-000000000002");

    private static GroundDrop Claimed(ulong until = 100UL) =>
        new(new ItemSlot(Wood, 5), SpawnTick: 10UL, s_owner, 7UL, until, 3_000UL) { IsKillLoot = true };

    private static GroundDrop Free(int quantity = 5) => new(new ItemSlot(Wood, quantity), SpawnTick: 10UL);

    [Theory]
    [InlineData(99UL, true)]
    [InlineData(100UL, false)]
    public void IsProtectedAt_ForAClaim_EndsAtTheProtectedTick(ulong tick, bool isProtected) =>
        Claimed().IsProtectedAt(tick).Should().Be(isProtected);

    [Theory]
    [InlineData(true, 50UL, true)]
    [InlineData(false, 50UL, false)]
    [InlineData(false, 100UL, true)]
    public void CanBePickedUpBy_WhileClaimed_IsTheOwnerAlone(bool isOwner, ulong tick, bool may) =>
        Claimed().CanBePickedUpBy(isOwner ? s_owner : s_other, tick).Should().Be(may);

    [Theory]
    [InlineData(70UL, 30, 1_000U)]
    [InlineData(100UL, 30, 0U)]
    [InlineData(99UL, 0, 1_000U)]
    public void ProtectionMillisecondsAt_CountsDownAtTheTickRate(ulong tick, ushort tickRate, uint milliseconds) =>
        Claimed().ProtectionMillisecondsAt(tick, tickRate).Should().Be(milliseconds);

    [Theory]
    [InlineData(true, true, 50UL, true)]
    [InlineData(true, false, 50UL, false)]
    [InlineData(false, true, 50UL, false)]
    [InlineData(true, true, 100UL, false)]
    public void IsFetchableBy_IsKillLootStillReservedForThatOwner(bool killLoot, bool isOwner, ulong tick, bool fetchable) =>
        (Claimed() with { IsKillLoot = killLoot }).IsFetchableBy(isOwner ? s_owner : s_other, tick).Should().Be(fetchable);

    [Theory]
    [InlineData(21UL, 0f, false)]
    [InlineData(22UL, 0f, true)]
    [InlineData(22UL, 32f * 32f, true)]
    [InlineData(22UL, (32f * 32f) + 1f, false)]
    public void IsCollectedByWalking_NeedsTheGraceAndTheRadius(ulong tick, float distanceSq, bool collected) =>
        Free().IsCollectedByWalking(s_other, tick, distanceSq).Should().Be(collected);

    [Fact]
    public void IsCollectedByWalking_ForTheThrower_WaitsUntilTheyHaveWalkedAway()
    {
        GroundDrop thrown = Free() with { DroppedBy = s_owner };

        thrown.IsCollectedByWalking(s_owner, 30UL, 0f).Should().BeFalse();
        thrown.IsCollectedByWalking(s_other, 30UL, 0f).Should().BeTrue();
        (thrown with { DropperRearmed = true }).IsCollectedByWalking(s_owner, 30UL, 0f).Should().BeTrue();
    }

    [Theory]
    [InlineData(true, (48f * 48f) + 1f, true)]
    [InlineData(true, 48f * 48f, false)]
    [InlineData(false, 10_000f, false)]
    public void TryRearm_IsForTheThrowerBeyondTheRearmRadius(bool isThrower, float distanceSq, bool rearms)
    {
        GroundDrop thrown = Free() with { DroppedBy = s_owner };

        thrown.TryRearm(isThrower ? s_owner : s_other, distanceSq, out GroundDrop after).Should().Be(rearms);

        after.DropperRearmed.Should().Be(rearms);
    }

    [Theory]
    [InlineData(5, 3, 100, 8, 0)]
    [InlineData(95, 10, 100, 100, 5)]
    public void TryTakeIn_AFreeStackOfTheSameItem_TakesWhatFits(int lying, int dropped, int maxStack, int together, int leftOver)
    {
        ItemSlot item = new(Wood, dropped);

        Free(lying).TryTakeIn(in item, fromProp: true, 0f, maxStack, out GroundDrop merged, out int over).Should().BeTrue();

        merged.Item.Quantity.Should().Be(together);
        merged.IsFromProp.Should().BeTrue();
        over.Should().Be(leftOver);
    }

    [Theory]
    [InlineData("claimed")]
    [InlineData("coins")]
    [InlineData("another item")]
    [InlineData("full")]
    [InlineData("too far")]
    public void TryTakeIn_WhatMayNotMerge_ChangesNothing(string why)
    {
        GroundDrop lying = why switch
        {
            "claimed" => Claimed(),
            "coins" => Free() with { Currency = CurrencyKind.Gold },
            "full" => Free(100),
            _ => Free(),
        };
        ItemSlot item = new(why == "another item" ? Wood + 1U : Wood, 3);
        float distanceSq = why == "too far" ? (24f * 24f) + 1f : 0f;

        lying.TryTakeIn(in item, fromProp: true, distanceSq, 100, out GroundDrop after, out int leftOver).Should().BeFalse();

        after.Should().Be(lying);
        leftOver.Should().Be(3);
    }

    [Fact]
    public void ForAnyone_IsAClaimThatProtectsNobody()
    {
        LootClaim claim = LootClaim.ForAnyone(90UL);

        claim.Should().Be(new LootClaim(Guid.Empty, 0UL, 0UL, 90UL));
        claim.IsKillLoot.Should().BeFalse();
    }

    [Fact]
    public void ForReward_IsTheOwnersForAsLongAsItLies()
    {
        LootClaim claim = LootClaim.ForReward(new GroundLootConfig { KillLootLifetimeSeconds = 10 }, s_owner, 7UL, 100UL, 30);

        claim.ProtectedUntilTick.Should().Be(100UL + claim.LifetimeTicks);
        claim.LifetimeTicks.Should().Be(300UL);
    }
}
