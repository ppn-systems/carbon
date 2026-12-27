// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>The life of one guild war: every event against every phase.</summary>
public sealed class GuildWarLifeTests
{
    private const ushort TickRate = 30;
    private const ulong Late = 1_000_000UL;

    private static readonly Guid s_challenger = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid s_challenged = new("22222222-2222-2222-2222-222222222222");

    public static TheoryData<string, GuildWarPhase> EveryEventAgainstEveryPhase
    {
        get
        {
            TheoryData<string, GuildWarPhase> data = new();
            foreach (string name in s_events.Keys)
            {
                foreach (GuildWarPhase phase in (GuildWarPhase[])
                    [GuildWarPhase.Challenged, GuildWarPhase.SignUp, GuildWarPhase.Deploying, GuildWarPhase.Fighting, GuildWarPhase.Ended])
                {
                    data.Add(name, phase);
                }
            }

            return data;
        }
    }

    // Each event, and the phases in which it is possible. It is asked late enough for every deadline.
    private static readonly Dictionary<string, (Func<GuildWar, bool> Do, GuildWarPhase[] Possible)> s_events = new()
    {
        ["accept"] = (war => war.Accept(1, Late), [GuildWarPhase.Challenged]),
        ["decline"] = (war => war.Decline(Late), [GuildWarPhase.Challenged]),
        ["withdraw"] = (war => war.Withdraw(Late), [GuildWarPhase.Challenged]),
        ["expire"] = (war => war.Expire(Late), [GuildWarPhase.Challenged]),
        ["cancel"] = (war => war.Cancel(Late), [GuildWarPhase.Challenged, GuildWarPhase.SignUp, GuildWarPhase.Deploying, GuildWarPhase.Fighting]),
        ["sign up"] = (war => war.SignUps.Add(0, Guid.NewGuid(), 0L, 10_000_000L, out _), [GuildWarPhase.SignUp]),
        ["sign off"] = (war => war.SignUps.Withdraw(0, Fighter(0, 0)), [GuildWarPhase.SignUp]),
        ["muster"] = (war => war.Muster(Late), [GuildWarPhase.SignUp]),
        ["deploy"] = (war => war.Muster(Late) && war.Deploy(Late, []), [GuildWarPhase.SignUp]),
        ["start"] = (war => war.Start(3, 3, Late, out _), [GuildWarPhase.Deploying]),
        ["count forfeit"] = (war => war.CountForfeit(0, 3, Late, out int lone) || lone == 1, [GuildWarPhase.Fighting]),
        ["finish"] = (war => war.Finish(-1, default, Late), [GuildWarPhase.Fighting]),
        ["drop"] = (war => war.Travellers.Drop(Fighter(0, 0), 0, 0UL, Late), [GuildWarPhase.Fighting]),
    };

    [Theory]
    [MemberData(nameof(EveryEventAgainstEveryPhase))]
    public void Event_InAPhase_IsPossibleOrChangesNothing(string name, GuildWarPhase phase)
    {
        (Func<GuildWar, bool> act, GuildWarPhase[] possible) = s_events[name];
        GuildWar war = InPhase(phase);
        (GuildWarPhase, ulong, int, int, int) before = (war.Phase, war.PhaseEndTick, war.Arena, war.SignUps.Of(0).Count, war.Winner);

        bool answered = act(war);

        answered.Should().Be(possible.Contains(phase));
        if (!possible.Contains(phase))
        {
            (war.Phase, war.PhaseEndTick, war.Arena, war.SignUps.Of(0).Count, war.Winner).Should().Be(before);
        }
    }

    [Fact]
    public void Deadlines_AreNotReachedEarly()
    {
        GuildWar challenged = InPhase(GuildWarPhase.Challenged);
        challenged.Expire(challenged.PhaseEndTick - 1UL).Should().BeFalse();
        challenged.Expire(challenged.PhaseEndTick).Should().BeTrue();
        challenged.ResultFor(0).Should().Be(GuildWarResult.Expired);

        GuildWar signing = InPhase(GuildWarPhase.SignUp);
        signing.Muster(signing.PhaseEndTick - 1UL).Should().BeFalse();
        signing.Muster(signing.PhaseEndTick).Should().BeTrue();
        signing.Muster(signing.PhaseEndTick).Should().BeFalse("the list goes out once");

        GuildWar camped = InPhase(GuildWarPhase.Deploying);
        camped.Start(3, 3, camped.PhaseEndTick - 1UL, out _).Should().BeFalse();
    }

    [Fact]
    public void Deploy_FieldsTheFirstSignUps_AndLeavesTheRestOver()
    {
        GuildWar war = InPhase(GuildWarPhase.SignUp, first: 6, second: 3);
        List<Guid> surplus = [];
        war.Muster(Late).Should().BeTrue();

        war.Deploy(Late, surplus).Should().BeTrue();

        war.Phase.Should().Be(GuildWarPhase.Deploying);
        war.PhaseEndTick.Should().Be(Late + ((ulong)GuildWarRules.DeploySeconds * TickRate));
        war.SignUps.Of(0).Should().Equal(Fighter(0, 0), Fighter(0, 1), Fighter(0, 2), Fighter(0, 3));
        surplus.Should().Equal(Fighter(0, 4), Fighter(0, 5));
        war.Travellers.ArrivingCount.Should().Be(7);
    }

    [Fact]
    public void Deploy_WithTooFewOnASide_EndsTheWar()
    {
        GuildWar war = InPhase(GuildWarPhase.SignUp, first: 3, second: 2);
        war.Muster(Late).Should().BeTrue();

        war.Deploy(Late, []).Should().BeTrue();

        war.ResultFor(1).Should().Be(GuildWarResult.NotEnough);
    }

    [Fact]
    public void Forfeit_RunsOutOnlyWhileASideStaysEmpty()
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);
        ulong wait = (ulong)GuildWarRules.ForfeitSeconds * TickRate;

        war.CountForfeit(3, 0, 100UL, out int lone).Should().BeFalse();
        lone.Should().Be(0);
        war.CountForfeit(3, 1, 101UL, out lone).Should().BeFalse();
        lone.Should().Be(-1);
        war.ForfeitTick.Should().Be(0UL);
        war.CountForfeit(3, 0, 200UL, out _).Should().BeFalse();
        war.CountForfeit(3, 0, 199UL + wait, out _).Should().BeFalse();
        war.CountForfeit(3, 0, 200UL + wait, out _).Should().BeTrue();
    }

    [Fact]
    public void BothSidesEmpty_CallsTheWarOff()
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);

        war.CountForfeit(0, 0, 100UL, out _).Should().BeFalse();

        war.ResultFor(0).Should().Be(GuildWarResult.Cancelled);
    }

    [Theory]
    [InlineData(-1, 0, GuildWarResult.Victory, GuildWarResult.Defeat, GuildWarRules.WinRenown, GuildWarRules.LossRenown)]
    [InlineData(1, 0, GuildWarResult.Defeat, GuildWarResult.Victory, GuildWarRules.LossRenown, GuildWarRules.WinRenown)]
    [InlineData(-1, -1, GuildWarResult.Draw, GuildWarResult.Draw, GuildWarRules.LossRenown, GuildWarRules.LossRenown)]
    public void Finish_NamesTheWinnerAndTheRenown(
        int forfeitWinner, int scorer, GuildWarResult first, GuildWarResult second, int firstRenown, int secondRenown)
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);
        if (scorer >= 0)
        {
            war.Board.AddDown(scorer);
        }

        war.Finish(forfeitWinner, default, Late).Should().BeTrue();

        (war.ResultFor(0), war.ResultFor(1)).Should().Be((first, second));
        (war.Renown(0), war.Renown(1)).Should().Be((firstRenown, secondRenown));
    }

    [Fact]
    public void Travellers_AreCalledBackOncePerWayThere()
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);
        Guid dropped = Fighter(1, 0);
        war.Travellers.Drop(dropped, 1, 500UL, 100UL).Should().BeTrue();

        war.Travellers.CallBack(dropped, out int side).Should().BeTrue();
        side.Should().Be(1);
        war.Travellers.CallBack(dropped, out _).Should().BeFalse();
        war.Travellers.Arrive(dropped, out _).Should().BeTrue();
        war.Travellers.Rejoin(dropped, out GuildWarDrop drop).Should().BeTrue();
        drop.Should().Be(new GuildWarDrop(1, 500UL, 100UL));
        war.Travellers.Rejoin(dropped, out _).Should().BeFalse("the drop is used up");
    }

    [Fact]
    public void Travellers_WhoseWarEnded_AreNotCalledBackForgottenOrRejoined()
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);
        Guid dropped = Fighter(1, 0);
        war.Travellers.Drop(dropped, 1, 500UL, 100UL).Should().BeTrue();
        war.Cancel(200UL).Should().BeTrue();

        war.Travellers.CallBack(dropped, out _).Should().BeFalse();
        war.Travellers.Forget(dropped).Should().BeFalse();
        war.Travellers.Rejoin(dropped, out _).Should().BeFalse(); // Last: it takes the drop either way.
    }

    [Fact]
    public void Drop_IsForgottenAfterASecondsGrace()
    {
        GuildWar war = InPhase(GuildWarPhase.Fighting);
        GuildWarDrop drop = new(0, 0UL, 100UL);

        war.Travellers.HasSettled(drop, 100UL + TickRate - 1UL).Should().BeFalse();
        war.Travellers.HasSettled(drop, 100UL + TickRate).Should().BeTrue();
    }

    [Fact]
    public void EndedWar_IsForgottenOnceNobodyIsThere_OrTheWaitHasRunOut()
    {
        GuildWar war = InPhase(GuildWarPhase.Deploying);
        war.Cancel(100UL).Should().BeTrue();
        ulong over = war.PhaseEndTick;

        war.CanBeForgotten(0, over - 1UL).Should().BeFalse();
        war.CanBeForgotten(0, over).Should().BeFalse("fighters are still on the way");
        war.CanBeForgotten(1, over + ((ulong)GuildWarRules.ArrivalWaitSeconds * TickRate)).Should().BeFalse();
        war.CanBeForgotten(0, over + ((ulong)GuildWarRules.ArrivalWaitSeconds * TickRate)).Should().BeTrue();
    }

    private static Guid Fighter(int side, int index) => new($"00000000-0000-0000-000{side}-{index + 1:D12}");

    private static GuildWar InPhase(GuildWarPhase phase, int first = 3, int second = 3)
    {
        GuildWar war = new(1U, s_challenger, s_challenged, 0UL, TickRate);
        if (phase == GuildWarPhase.Challenged)
        {
            return war;
        }

        war.Accept(0, 0UL).Should().BeTrue();
        for (int i = 0; i < first; i++)
        {
            war.SignUps.Add(0, Fighter(0, i), 0L, 10_000_000L, out _).Should().BeTrue();
        }

        for (int i = 0; i < second; i++)
        {
            war.SignUps.Add(1, Fighter(1, i), 0L, 10_000_000L, out _).Should().BeTrue();
        }

        if (phase == GuildWarPhase.SignUp)
        {
            return war;
        }

        war.Muster(war.PhaseEndTick).Should().BeTrue();
        war.Deploy(war.PhaseEndTick, []).Should().BeTrue();
        if (phase == GuildWarPhase.Deploying)
        {
            return war;
        }

        war.Start(first, second, war.PhaseEndTick, out _).Should().BeTrue();
        if (phase == GuildWarPhase.Ended)
        {
            war.Cancel(war.PhaseEndTick).Should().BeTrue();
        }

        return war;
    }
}
