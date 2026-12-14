// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class BountyBoardUiTests
{
    [Fact]
    public void BountyTierCatalog_ForSlot_ReturnsEightAscendingTiersWithValidChances()
    {
        BountyTierCatalog.TierCount.Should().Be(8);
        BountyTierCatalog.MaxDailyTurns.Should().Be(10);

        int prevMaxGold = 0;
        for (int i = 0; i < BountyTierCatalog.TierCount; i++)
        {
            BountyTierSpec spec = BountyTierCatalog.ForSlot(i);
            spec.Tier.Should().Be((BountyTier)i);
            spec.MinGold.Should().BeLessThan(spec.MaxGold);
            spec.MaxGold.Should().BeGreaterThan(prevMaxGold);
            spec.MinDiamonds.Should().BeLessThanOrEqualTo(spec.MaxDiamonds);
            spec.MinTickets.Should().BeLessThanOrEqualTo(spec.MaxTickets);
            (spec.DiamondChancePercent + spec.TicketChancePercent).Should().BeLessThan(100);
            spec.MinCount.Should().BeLessThanOrEqualTo(spec.MaxCount);
            prevMaxGold = spec.MaxGold;
        }
    }

    [Fact]
    public void BountyBoardView_HasActiveContract_AndRemainingDailyTurns_WorkCorrectly()
    {
        BountyBoardView idle = new(
            1,
            [
                new BountyContractView(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, 40, 0, 0, 0, 2),
                new BountyContractView(1, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, 90, 0, 0, 0, 3),
            ],
            DailyTurnsUsed: 3,
            MaxDailyTurns: 10);
        idle.HasActiveContract.Should().BeFalse();
        idle.HasReadyToClaim.Should().BeFalse();
        idle.RemainingDailyTurns.Should().Be(7);

        BountyBoardView active = new(
            1,
            [
                new BountyContractView(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Accepted, 101, 8, 3, 40, 0, 0, 0, 2),
                new BountyContractView(1, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, 90, 0, 0, 0, 3),
            ],
            DailyTurnsUsed: 10,
            MaxDailyTurns: 10);
        active.HasActiveContract.Should().BeTrue();
        active.HasReadyToClaim.Should().BeFalse();
        active.RemainingDailyTurns.Should().Be(0);

        BountyBoardView completed = new(
            1,
            [
                new BountyContractView(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Completed, 101, 8, 8, 40, 0, 0, 0, 2),
                new BountyContractView(1, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Available, 0, 0, 0, 90, 0, 0, 0, 3),
            ]);
        completed.HasActiveContract.Should().BeTrue();
        completed.HasReadyToClaim.Should().BeTrue();
        completed.RemainingDailyTurns.Should().Be(10);
    }

    [Fact]
    public void BountyBoardLayout_HitTest_ResolvesCloseAndAllEightTierButtonsInTwoColumns()
    {
        const int vw = 1280;
        const int vh = 720;
        (float ox, float oy) = BountyBoardLayout.Origin(vw, vh);

        RectangleF close = BountyBoardLayout.CloseRect(ox, oy);
        BountyBoardLayout.HitTest(new Vector2(close.X + (close.Width * 0.5f), close.Y + (close.Height * 0.5f)), vw, vh, 8, out _)
            .Should().Be(BountyBoardTarget.Close);

        for (byte i = 0; i < 8; i++)
        {
            RectangleF action = BountyBoardLayout.ActionRect(BountyBoardLayout.CardRect(ox, oy, i));
            BountyBoardTarget target = BountyBoardLayout.HitTest(
                new Vector2(action.X + (action.Width * 0.5f), action.Y + (action.Height * 0.5f)),
                vw,
                vh,
                8,
                out byte slot);
            target.Should().Be(BountyBoardTarget.Action);
            slot.Should().Be(i);
        }
    }
}
