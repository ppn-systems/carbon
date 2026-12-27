// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Duels;
using System;
using Carbon.Application.World.Duels;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Duels;
using FluentAssertions;
using Xunit;
using static Carbon.Host.Tests.AgreementFixture;

namespace Carbon.Host.Tests;

/// <summary>Which refusal a duel answers with when several apply, and the edges of its limit (ADR-084).</summary>
public sealed class DuelRefusalOrderTests
{
    [Fact]
    public void Invite_WithSeveralReasonsAgainstIt_IsRefusedForTheFirstOfThem()
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        duels.ApplyLocked(Carol, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.None);

        ulong target = 0UL;
        AgreementTable<DuelResult> table = new(
            () => duels.ApplyLocked(Alice, DuelAction.Invite, target),
            (DuelResult.Cancelled, () => f.World.Doors.IsClosed = true, () => f.World.Doors.IsClosed = false),
            (DuelResult.NotFound, () => target = Nobody, () => target = f.NetworkId(Alice)),
            (DuelResult.NotFound, () => { }, () => target = f.NetworkId(Bob)),
            (DuelResult.Dead, () => f.Player(Bob).IsDead = true, () => f.Player(Bob).IsDead = false),
            (DuelResult.Busy, () => f.Player(Bob).LingerUntilTick = 1_000_000UL, () => f.Player(Bob).LingerUntilTick = 0UL),
            (DuelResult.InCombat, () => f.Fight(Bob), () => f.Player(Bob).LastCombatDamageTick = 0UL),
            (DuelResult.Busy, () => f.Player(Bob).IsGodMode = true, () => f.Player(Bob).IsGodMode = false),
            (DuelResult.Busy, () => f.Enlist(Alice), () => f.Player(Alice).Bout = null),
            (DuelResult.Blocked, () => f.Blocks.Blocked.Add((Bob, "Alice")), f.Blocks.Blocked.Clear),
            (DuelResult.TooFar, () => f.Place(Bob, 6f), () => f.Place(Bob, 1f)),
            (DuelResult.Busy, () => { }, () => duels.ApplyLocked(Carol, DuelAction.Forfeit, 0UL)));

        duels.ApplyLocked(Nobody, DuelAction.Invite, target).Should().Be(DuelResult.NotFound, "the challenger is looked up first");
        table.Check();
        duels.ApplyLocked(Alice, DuelAction.Invite, target).Should().Be(DuelResult.None, "nothing is left against it");
    }

    [Fact]
    public void Invite_WithATradeWaiting_IsBusyBeforeTheBlock()
    {
        AgreementFixture f = new();
        _ = f.World.PlayerTrades.RequestLocked(Alice, f.NetworkId(Carol));
        f.Blocks.Blocked.Add((Bob, "Alice"));

        f.World.DuelRules.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.Busy);
    }

    [Fact]
    public void Invite_AfterThreeInAMinute_IsRefusedBeforeThePairIsLookedAt()
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        for (int i = 0; i < 3; i++)
        {
            InviteAndWithdraw(duels, f);
        }

        f.Player(Bob).IsDead = true;

        duels.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.RateLimited);
        duels.ApplyLocked(Alice, DuelAction.Invite, Nobody).Should().Be(DuelResult.NotFound, "there is no one to ask");
    }

    [Fact]
    public void Invite_InATown_IsRefusedForThePlaceBeforeThePair()
    {
        AgreementFixture f = new(WorldKind.TownHub);
        f.Player(Bob).IsDead = true;

        f.World.DuelRules.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.NotHere);
    }

    [Fact]
    public void Accept_WithSeveralReasonsAgainstIt_IsRefusedForTheFirstOfThem()
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        ulong named = 0UL;
        (DuelResult Expected, Action Apply, Action Undo)[] rows =
        [
            (DuelResult.Cancelled, () => f.World.Doors.IsClosed = true, () => f.World.Doors.IsClosed = false),
            (DuelResult.NotFound, () => named = f.NetworkId(Carol), () => named = f.NetworkId(Alice)),
            (DuelResult.Dead, () => f.Player(Alice).IsDead = true, () => f.Player(Alice).IsDead = false),
            (DuelResult.Busy, () => f.Player(Alice).LingerUntilTick = 1_000_000UL, () => f.Player(Alice).LingerUntilTick = 0UL),
            (DuelResult.InCombat, () => f.Fight(Bob), () => f.Player(Bob).LastCombatDamageTick = 0UL),
            // No trade can be asked for while the invitation waits (ADR-147), so a bout is what makes a player busy here.
            (DuelResult.Busy, () => f.Enlist(Alice), () => f.Player(Alice).Bout = null),
            (DuelResult.Blocked, () => f.Blocks.Blocked.Add((Alice, "Bob")), f.Blocks.Blocked.Clear),
            (DuelResult.TooFar, () => f.Place(Bob, 6f), () => f.Place(Bob, 1f)),
        ];
        for (int first = 0; first < rows.Length; first++)
        {
            f.Step(61 * Second);
            duels.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.None);
            named = f.NetworkId(Alice);
            for (int i = first; i < rows.Length; i++)
            {
                rows[i].Apply();
            }

            duels.ApplyLocked(Bob, DuelAction.Accept, named).Should().Be(rows[first].Expected, "row " + first);
            for (int i = first; i < rows.Length; i++)
            {
                rows[i].Undo();
            }

            duels.RemovePlayerLocked(Alice);
        }
    }

    [Fact]
    public void Invite_AFourthOne_WaitsUntilTheFirstLeftTheMinute()
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        ulong first = f.World.CurrentTick;
        InviteAndWithdraw(duels, f);
        f.Step(Second);
        InviteAndWithdraw(duels, f);
        InviteAndWithdraw(duels, f);

        f.StepTo(first + (60 * Second) - 1UL);
        duels.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.RateLimited);
        f.Step(1);
        InviteAndWithdraw(duels, f);
        duels.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.RateLimited, "the second and third are still in it");
    }

    [Fact]
    public void Tick_OnAWholeSecond_ForgetsAChallengerWhoseNewestChallengeIsAMinuteOld()
    {
        AgreementFixture f = new();
        DuelService duels = f.World.DuelRules;
        InviteAndWithdraw(duels, f);
        f.Step(10 * Second);
        ulong newest = f.World.CurrentTick;
        InviteAndWithdraw(duels, f);
        ulong due = (newest + (60 * Second) + Second - 1UL) / Second * Second;

        f.StepTo(due - 1UL);
        duels.ChallengerCount.Should().Be(1);
        f.Step(1);
        duels.ChallengerCount.Should().Be(0);
    }

    private static void InviteAndWithdraw(DuelService duels, AgreementFixture f)
    {
        duels.ApplyLocked(Alice, DuelAction.Invite, f.NetworkId(Bob)).Should().Be(DuelResult.None);
        duels.ApplyLocked(Alice, DuelAction.Forfeit, 0UL).Should().Be(DuelResult.None);
    }
}
