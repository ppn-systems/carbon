// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Trading;
using Carbon.Contracts.Items.Exchange;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class TradeAgreementTests
{
    private const ulong ConfirmDelay = 90UL;
    private const ulong Timeout = 600UL;

    [Fact]
    public void Accept_WhenRequested_OpensTheTrade()
    {
        TradeAgreement session = NewSession();

        session.IsRunning.Should().BeFalse("an unanswered request takes no offers");
        session.Accept();

        session.Phase.Should().Be(PlayerTradePhase.Open);
        session.IsRunning.Should().BeTrue();
    }

    [Fact]
    public void TryLock_WithStaleRevision_IsRefusedAndLocksNothing()
    {
        TradeAgreement session = OpenSession();

        session.TryLock(0, session.Revision + 1, now: 10).Should().BeFalse("the window showed another revision");
        session.IsLocked(0).Should().BeFalse();
    }

    [Fact]
    public void TryLock_BothSides_EntersLockedAndStartsTheCountdown()
    {
        TradeAgreement session = OpenSession();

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
        TradeAgreement session = OpenSession();
        session.TryConfirm(0, session.Revision, now: 1_000).Should().BeFalse("confirm needs both offers locked");

        LockBoth(session, now: 10);
        session.TryConfirm(0, session.Revision, now: 10 + ConfirmDelay - 1).Should().BeFalse("the countdown has not run out");
        session.TryConfirm(0, session.Revision + 1, now: 10 + ConfirmDelay).Should().BeFalse("stale revision");
        session.IsConfirmed(0).Should().BeFalse();
    }

    [Fact]
    public void TryConfirm_BothSidesAfterCountdown_IsConfirmedByBoth()
    {
        TradeAgreement session = OpenSession();
        LockBoth(session, now: 10);

        session.TryConfirm(0, session.Revision, now: 10 + ConfirmDelay).Should().BeTrue();
        session.IsConfirmedByBoth.Should().BeFalse();
        session.TryConfirm(1, session.Revision, now: 10 + ConfirmDelay).Should().BeTrue();

        session.IsConfirmedByBoth.Should().BeTrue();
    }

    [Fact]
    public void ReplaceOffer_WhileLocked_DropsLocksAndRaisesRevision()
    {
        TradeAgreement session = OpenSession();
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
        session.OfferOf(1).Gold.Should().Be(25);
        session.OfferOf(1).Lines.Should().ContainSingle().Which.BagSlot.Should().Be(3);
    }

    [Fact]
    public void Unlock_WhileLocked_ReturnsToOpenWithSameRevision()
    {
        TradeAgreement session = OpenSession();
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
        TradeAgreement session = OpenSession();

        session.TryClose().Should().BeTrue();
        session.TryClose().Should().BeFalse("a closed trade is closed once");
        session.Phase.Should().Be(PlayerTradePhase.Closed);
        session.IsRunning.Should().BeFalse();
    }

    [Fact]
    public void HasRequestExpired_FromTheTimeoutTickWhileUnanswered_IsTrue()
    {
        TradeAgreement session = NewSession();

        session.HasRequestExpired(Timeout - 1).Should().BeFalse();
        session.HasRequestExpired(Timeout).Should().BeTrue();
        session.Accept();
        session.HasRequestExpired(Timeout).Should().BeFalse("an accepted trade waits for no answer");
    }

    [Fact]
    public void Accept_AfterTheTradeClosed_LeavesItClosed()
    {
        TradeAgreement session = NewSession();
        _ = session.TryClose();

        session.Accept();

        session.Phase.Should().Be(PlayerTradePhase.Closed);
    }

    [Fact]
    public void ReplaceOffer_Again_ReplacesTheWholeOfferOfThatSideOnly()
    {
        TradeAgreement session = OpenSession();
        session.ReplaceOffer(0, gold: 5, [new PlayerTradeLine(1, new ItemSlot(7, 2)), new PlayerTradeLine(2, new ItemSlot(8, 1))]);

        session.ReplaceOffer(0, gold: 0, []);

        session.OfferOf(0).Gold.Should().Be(0);
        session.OfferOf(0).Lines.Should().BeEmpty();
        session.OfferOf(1).Lines.Should().BeEmpty();
        session.Revision.Should().Be(3U);
    }

    private static TradeAgreement NewSession() => new(startTick: 0, Timeout, ConfirmDelay);

    private static TradeAgreement OpenSession()
    {
        TradeAgreement session = NewSession();
        session.Accept();
        return session;
    }

    private static void LockBoth(TradeAgreement session, ulong now)
    {
        _ = session.TryLock(0, session.Revision, now);
        _ = session.TryLock(1, session.Revision, now);
    }
}
