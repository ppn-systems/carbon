// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Gameplay.Bounties;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Abandoning asks first, and the board follows the game day (ADR-077 D4).</summary>
public sealed class BountyDayTests
{
    private static readonly BountyContractView s_accepted =
        new(0, BountyObjectiveKind.KillOverworldMonster, BountySlotState.Accepted, 1, 5, 0, 10, 0UL, 0, 0);

    [Fact]
    public void Abandon_AsksOnce_ThenSends()
    {
        RecordingWorldSession session = NewSession();
        AbandonConfirm confirm = new();

        confirm.Press(session.Bounties, session.Bounties.Board.PendingAbandonSlot, 0, (3, 4), 10.0).Should().BeFalse();
        session.Bounties.Board.PendingAbandonSlot.Should().Be(0);
        confirm.Press(session.Bounties, session.Bounties.Board.PendingAbandonSlot, 0, (3, 4), 10.1).Should().BeFalse("a double click is one press");
        session.Commands.Should().BeEmpty();

        confirm.Press(session.Bounties, session.Bounties.Board.PendingAbandonSlot, 0, (3, 4), 11.0).Should().BeTrue();

        session.Commands.Should().Equal("Abandon(0)");
        session.Bounties.Board.PendingAbandonSlot.Should().BeNull();
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void DayChange_AsksOnce_OnlyWhenOffersOfTheOldDayShow(bool boardOpen, bool holdsContract, bool asks)
    {
        RecordingWorldSession session = NewSession();
        session.BountyBoard = new BountyBoardView(1, holdsContract ? [s_accepted] : []);
        session.BountyClockDay = 1;
        BountyDayWatch watch = new(session, static () => 5.0);
        watch.Update(boardOpen, (0, 0), 100.0);
        session.BountyClockDay = 2;
        watch.Update(boardOpen, (0, 0), 101.0);
        session.Commands.Should().BeEmpty("it waits first");

        watch.Update(boardOpen, (0, 0), 106.0);
        watch.Update(boardOpen, (0, 0), 120.0);

        session.Commands.Should().HaveCount(asks ? 1 : 0);
    }

    [Theory]
    [InlineData(0f, 1440)]
    [InlineData(18.5f, 330)]
    [InlineData(23.99f, 1)]
    public void TimeLeft_CountsToHourZero(float hour, int minutes) =>
        BountyDayText.MinutesLeft(hour).Should().Be(minutes);

    [Fact]
    public void DayLine_CountsDownForOpenOffers_AndSaysThatAContractWaits()
    {
        BountyDayText text = new();

        text.For(holdsContract: false, hour: 18.5f).Should().Contain("5:30");
        text.For(holdsContract: true, hour: 18.5f).Should().Be(GameText.Get("bounty.waits")).And.NotContain("5:30");
        text.For(holdsContract: true, hour: null).Should().Be(GameText.Get("bounty.waits"));
        text.For(holdsContract: false, hour: null).Should().BeNull();
    }

    private static RecordingWorldSession NewSession() => new() { BountyBoard = new BountyBoardView(1, [s_accepted]) };
}
