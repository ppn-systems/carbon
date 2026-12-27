// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Duels;
using System;
using Carbon.Application.World.Duels;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Items.Exchange;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.AgreementFixture;

namespace Carbon.Host.Tests;

/// <summary>Which refusal a trade answers with when several apply, and the edges of its clocks (ADR-059).</summary>
public sealed class TradeRefusalOrderTests
{
    [Fact]
    public void Request_WithSeveralReasonsAgainstIt_IsRefusedForTheFirstOfThem()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: false).Should().Be(PlayerTradeResult.None);
        trades.RequestLocked(Bob, f.NetworkId(Alice)).Should().Be(PlayerTradeResult.None);

        // Waiting it out also ends the fight, so the fight starts again.
        void WaitOutTheCooldown()
        {
            f.Step(30 * Second);
            f.Fight(Bob);
        }

        ulong target = 0UL;
        AgreementTable<PlayerTradeResult> table = new(
            () => trades.RequestLocked(Alice, target),
            (PlayerTradeResult.NotFound, () => target = Nobody, () => target = f.NetworkId(Alice)),
            (PlayerTradeResult.Invalid, () => { }, () => target = f.NetworkId(Bob)),
            (PlayerTradeResult.Busy, () => { }, () => trades.RemovePlayerLocked(Alice)),
            (PlayerTradeResult.Busy, () => f.Blocks.Blocked.Add((Bob, "Alice")), f.Blocks.Blocked.Clear),
            (PlayerTradeResult.Cooldown, () => { }, WaitOutTheCooldown),
            (PlayerTradeResult.Busy, () => f.Player(Bob).IsDead = true, () => f.Player(Bob).IsDead = false),
            (PlayerTradeResult.InCombat, () => f.Fight(Bob), () => f.Player(Bob).LastCombatDamageTick = 0UL),
            (PlayerTradeResult.TooFar, () => f.Place(Bob, 6f), () => f.Place(Bob, 1f)));

        trades.RequestLocked(Nobody, target).Should().Be(PlayerTradeResult.NotFound, "the asker is looked up first");
        table.Check();
        trades.RequestLocked(Alice, target).Should().Be(PlayerTradeResult.None, "nothing is left against it");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Request_FromAPairThatMayNotTrade_IsRefusedAsBusy(int reason)
    {
        AgreementFixture f = new();
        switch (reason)
        {
            case 1: f.Enlist(Bob); break;
            case 2: f.Player(Bob).LingerUntilTick = f.World.CurrentTick + 100UL; break;
            case 3: f.Enlist(Alice); break;
            default: f.Player(Alice).IsDead = true; break;
        }

        f.Fight(Bob);
        f.Place(Bob, 6f);

        f.World.PlayerTrades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.Busy);
    }

    [Fact]
    public void Request_AfterThreeInAMinute_IsRefusedBeforeAnythingElseAboutTheTarget()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: false).Should().Be(PlayerTradeResult.None);
        SendAndCancel(trades, f, id: 2U, to: Carol);
        SendAndCancel(trades, f, id: 3U, to: Carol);

        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.RateLimited, "the limit comes before the cooldown");
        trades.RequestLocked(Alice, Nobody).Should().Be(PlayerTradeResult.RateLimited);
        trades.RequestLocked(Alice, f.NetworkId(Alice)).Should().Be(PlayerTradeResult.RateLimited);
    }

    [Fact]
    public void Accept_WithSeveralReasonsAgainstIt_IsRefusedForTheFirstOfThem()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        (PlayerTradeResult Expected, Action Apply, Action Undo)[] rows =
        [
            (PlayerTradeResult.NotFound, () => { }, () => { }),
            (PlayerTradeResult.Busy, () => f.Player(Alice).IsDead = true, () => f.Player(Alice).IsDead = false),
            (PlayerTradeResult.InCombat, () => f.Fight(Bob), () => f.Player(Bob).LastCombatDamageTick = 0UL),
            (PlayerTradeResult.TooFar, () => f.Place(Bob, 6f), () => f.Place(Bob, 1f)),
        ];
        for (int first = 0; first < rows.Length; first++)
        {
            f.Step(61 * Second);
            trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
            for (int i = first; i < rows.Length; i++)
            {
                rows[i].Apply();
            }

            ulong named = first == 0 ? f.NetworkId(Carol) : f.NetworkId(Alice);
            trades.RespondLocked(Bob, named, accept: true).Should().Be(rows[first].Expected, "row " + first);
            for (int i = first; i < rows.Length; i++)
            {
                rows[i].Undo();
            }

            trades.RemovePlayerLocked(Alice);
        }
    }

    [Theory]
    [InlineData(Alice, Bob)]
    [InlineData(Alice, Carol)]
    [InlineData(Bob, Alice)]
    [InlineData(Carol, Alice)]
    public void Request_ToOrFromAPlayerWithADuelInvitationWaiting_IsBusyAndTheDuelCanStillBeAccepted(ulong asker, ulong asked)
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        duels.ApplyLocked(Carol, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.None);

        f.World.PlayerTrades.RequestLocked(asker, f.NetworkId(asked)).Should().Be(PlayerTradeResult.Busy);

        duels.ApplyLocked(Bob, DuelAction.Accept, f.NetworkId(Carol)).Should().Be(DuelResult.None);
    }

    [Fact]
    public void Decline_FromAPairThatMayNotTrade_IsStillTaken()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        f.Place(Bob, 6f);
        f.Fight(Bob);

        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: false).Should().Be(PlayerTradeResult.None);
    }

    [Fact]
    public void Request_AFourthOne_WaitsUntilTheFirstLeftTheMinute()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        ulong first = f.World.CurrentTick;
        SendAndCancel(trades, f, id: 1U);
        f.Step(Second);
        SendAndCancel(trades, f, id: 2U);
        SendAndCancel(trades, f, id: 3U);

        f.StepTo(first + (60 * Second) - 1UL);
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.RateLimited);
        f.Step(1);
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.CommandLocked(Alice, 4U, PlayerTradeAction.Cancel, 1U).Should().Be(PlayerTradeResult.None);
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.RateLimited, "the second and third are still in it");
    }

    [Fact]
    public void Request_AfterADecline_IsTakenOnTheTickTheCooldownRunsOut()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        ulong declined = f.World.CurrentTick;
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: false).Should().Be(PlayerTradeResult.None);

        f.StepTo(declined + (30 * Second) - 1UL);
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.Cooldown);
        f.Step(1);
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
    }

    [Fact]
    public void Tick_OnAWholeMinute_ForgetsTheLimitsAndCooldownsThatRanOut()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        const ulong Minute = 60 * Second;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: false).Should().Be(PlayerTradeResult.None);

        // The first whole minute: the cooldown ran out, the request is not yet a minute old.
        f.StepTo(Minute - 1UL);
        trades.CooldownCount.Should().Be(1, "it is forgotten on a whole minute only");
        trades.RequesterCount.Should().Be(1);
        f.Step(1);
        trades.CooldownCount.Should().Be(0);
        trades.RequesterCount.Should().Be(1);

        // A decline just before the next one still holds someone off after it.
        f.StepTo((2 * Minute) - Second);
        trades.RequestLocked(Carol, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Carol), accept: false).Should().Be(PlayerTradeResult.None);
        f.StepTo(2 * Minute);
        trades.RequesterCount.Should().Be(1, "Alice's request left the window, Carol's has not");
        trades.CooldownCount.Should().Be(1);
        f.StepTo(3 * Minute);
        trades.RequesterCount.Should().Be(0);
        trades.CooldownCount.Should().Be(0);
    }

    [Fact]
    public void Confirm_IsTakenFromTheTickTheCountdownEnds()
    {
        AgreementFixture f = new();
        PlayerTradeService trades = f.World.PlayerTrades;
        trades.RequestLocked(Alice, f.NetworkId(Bob)).Should().Be(PlayerTradeResult.None);
        trades.RespondLocked(Bob, f.NetworkId(Alice), accept: true).Should().Be(PlayerTradeResult.None);
        trades.CommandLocked(Alice, 1U, PlayerTradeAction.Lock, 1U).Should().Be(PlayerTradeResult.None);
        trades.CommandLocked(Bob, 1U, PlayerTradeAction.Lock, 1U).Should().Be(PlayerTradeResult.None);
        ulong locked = f.World.CurrentTick;

        f.StepTo(locked + (3 * Second) - 1UL);
        trades.CommandLocked(Alice, 1U, PlayerTradeAction.Confirm, 1U).Should().Be(PlayerTradeResult.Invalid);
        f.Step(1);
        trades.CommandLocked(Alice, 1U, PlayerTradeAction.Confirm, 1U).Should().Be(PlayerTradeResult.None);
    }

    private static void SendAndCancel(PlayerTradeService trades, AgreementFixture f, uint id, ulong to = Bob)
    {
        trades.RequestLocked(Alice, f.NetworkId(to)).Should().Be(PlayerTradeResult.None);
        trades.CommandLocked(Alice, id, PlayerTradeAction.Cancel, 1U).Should().Be(PlayerTradeResult.None);
    }
}
