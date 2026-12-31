// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties;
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
    public void BountyBoardLayout_HitTest_ResolvesCloseEveryPosterAndTheButtonThatIsDrawn()
    {
        RectangleF panel = BountyBoardLayout.Panel(1280, 720);

        BountyBoardLayout.HitTest(BountyBoardLayout.Close(in panel).Center, in panel, 8, hasButton: true, out _).Should().Be(BountyBoardTarget.Close);
        for (byte i = 0; i < 8; i++)
        {
            BountyBoardLayout.HitTest(BountyBoardLayout.Poster(in panel, i).Center, in panel, 8, hasButton: true, out byte slot)
                .Should().Be(BountyBoardTarget.Poster);
            slot.Should().Be(i);
        }

        Vector2 button = BountyBoardLayout.Button(in panel).Center;
        BountyBoardLayout.HitTest(button, in panel, 8, hasButton: true, out _).Should().Be(BountyBoardTarget.Button);
        BountyBoardLayout.HitTest(button, in panel, 8, hasButton: false, out _).Should().Be(BountyBoardTarget.None, "nothing answers where nothing is drawn");
    }
}
