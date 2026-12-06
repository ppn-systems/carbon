// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Items;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PlayerTradeSessionTests
{
    private const ulong ConfirmDelay = 90UL;

    [Fact]
    public void Accept_WhenRequested_OpensTheTrade()
    {
        PlayerTradeSession session = NewSession();

        session.IsRunning.Should().BeFalse("an unanswered request takes no offers");
        session.Accept();

        session.Phase.Should().Be(PlayerTradePhase.Open);
        session.IsRunning.Should().BeTrue();
    }

    [Fact]
    public void TryLock_WithStaleRevision_IsRefusedAndLocksNothing()
    {
        PlayerTradeSession session = OpenSession();

        session.TryLock(0, session.Revision + 1, now: 10).Should().BeFalse("the window showed another revision");
        session.IsLocked(0).Should().BeFalse();
    }

    [Fact]
    public void TryLock_BothSides_EntersLockedAndStartsTheCountdown()
    {
        PlayerTradeSession session = OpenSession();

        session.TryLock(0, session.Revision, now: 10).Should().BeTrue();
        session.Phase.Should().Be(PlayerTradePhase.Open, "one lock is not enough");
        session.TryLock(1, session.Revision, now: 12).Should().BeTrue();

        session.Phase.Should().Be(PlayerTradePhase.Locked);
        session.LockedTick.Should().Be(12UL);
        session.ConfirmOpensAt.Should().Be(12UL + ConfirmDelay);
    }

    [Fact]
    public void TryConfirm_BeforeCountdownOrWhileOpen_IsRefused()
    {
        PlayerTradeSession session = OpenSession();
        session.TryConfirm(0, session.Revision, now: 1_000).Should().BeFalse("confirm needs both offers locked");

        LockBoth(session, now: 10);
        session.TryConfirm(0, session.Revision, now: 10 + ConfirmDelay - 1).Should().BeFalse("the countdown has not run out");
        session.TryConfirm(0, session.Revision + 1, now: 10 + ConfirmDelay).Should().BeFalse("stale revision");
        session.IsConfirmed(0).Should().BeFalse();
    }

    [Fact]
    public void TryConfirm_BothSidesAfterCountdown_IsConfirmedByBoth()
    {
        PlayerTradeSession session = OpenSession();
        LockBoth(session, now: 10);

        session.TryConfirm(0, session.Revision, now: 10 + ConfirmDelay).Should().BeTrue();
        session.IsConfirmedByBoth.Should().BeFalse();
        session.TryConfirm(1, session.Revision, now: 10 + ConfirmDelay).Should().BeTrue();

        session.IsConfirmedByBoth.Should().BeTrue();
    }

    [Fact]
    public void ReplaceOffer_WhileLocked_DropsLocksAndRaisesRevision()
    {
        PlayerTradeSession session = OpenSession();
        LockBoth(session, now: 10);
        _ = session.TryConfirm(0, session.Revision, now: 10 + ConfirmDelay);
        uint before = session.Revision;

        session.ReplaceOffer(1, gold: 25, [new PlayerTradeLine(3, new ItemSlot(7, 2))]);

        session.Phase.Should().Be(PlayerTradePhase.Open, "a changed offer must be locked again");
        session.Revision.Should().Be(before + 1);
        session.IsLocked(0).Should().BeFalse();
        session.IsLocked(1).Should().BeFalse();
        session.IsConfirmed(0).Should().BeFalse();
        session.LockedTick.Should().Be(0UL);
        session.Offers[1].Gold.Should().Be(25);
        session.Offers[1].Lines.Should().ContainSingle().Which.BagSlot.Should().Be(3);
    }

    [Fact]
    public void Unlock_WhileLocked_ReturnsToOpenWithSameRevision()
    {
        PlayerTradeSession session = OpenSession();
        LockBoth(session, now: 10);
        uint before = session.Revision;

        session.Unlock();

        session.Phase.Should().Be(PlayerTradePhase.Open);
        session.Revision.Should().Be(before);
        session.IsLocked(0).Should().BeFalse();
    }

    [Fact]
    public void TryClose_Twice_ClosesOnce()
    {
        PlayerTradeSession session = OpenSession();

        session.TryClose().Should().BeTrue();
        session.TryClose().Should().BeFalse("a closed trade is closed once");
        session.Phase.Should().Be(PlayerTradePhase.Closed);
        session.IsRunning.Should().BeFalse();
    }

    private static PlayerTradeSession NewSession() => new(1, requester: 11, target: 22, startTick: 0, ConfirmDelay);

    private static PlayerTradeSession OpenSession()
    {
        PlayerTradeSession session = NewSession();
        session.Accept();
        return session;
    }

    private static void LockBoth(PlayerTradeSession session, ulong now)
    {
        _ = session.TryLock(0, session.Revision, now);
        _ = session.TryLock(1, session.Revision, now);
    }
}
