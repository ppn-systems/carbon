// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>What stands between guild wars: who may ask what, the arenas, the pause of a pair and the day.</summary>
public sealed class GuildWarBetweenRulesTests
{
    private const long Day = 86_400_000L;

    private static readonly Guid s_a = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid s_b = new("22222222-2222-2222-2222-222222222222");
    private static readonly Guid s_c = new("33333333-3333-3333-3333-333333333333");

    [Theory]
    // Closing comes first, and only stops what declares or joins.
    [InlineData(GuildWarAction.Challenge, GuildRank.Member, true, GuildWarPhase.None, 0, true, false, GuildWarStep.None, GuildWarResult.Busy)]
    [InlineData(GuildWarAction.Accept, GuildRank.Leader, true, GuildWarPhase.Challenged, 1, false, false, GuildWarStep.None, GuildWarResult.Busy)]
    [InlineData(GuildWarAction.SignUp, GuildRank.Member, true, GuildWarPhase.SignUp, 0, false, false, GuildWarStep.None, GuildWarResult.Busy)]
    [InlineData(GuildWarAction.Decline, GuildRank.Leader, true, GuildWarPhase.Challenged, 1, false, false, GuildWarStep.Decline, GuildWarResult.None)]
    [InlineData(GuildWarAction.Leave, GuildRank.Member, true, GuildWarPhase.SignUp, 0, false, false, GuildWarStep.SignOff, GuildWarResult.None)]
    // Challenge: the rank before the open war.
    [InlineData(GuildWarAction.Challenge, GuildRank.Member, false, GuildWarPhase.SignUp, 0, true, false, GuildWarStep.None, GuildWarResult.NotOfficer)]
    [InlineData(GuildWarAction.Challenge, GuildRank.Officer, false, GuildWarPhase.Challenged, 0, true, false, GuildWarStep.None, GuildWarResult.Busy)]
    [InlineData(GuildWarAction.Challenge, GuildRank.Officer, false, GuildWarPhase.None, -1, true, false, GuildWarStep.Challenge, GuildWarResult.None)]
    // Answer: the rank before the war; only the challenged answer, the challengers only withdraw, naming nobody.
    [InlineData(GuildWarAction.Accept, GuildRank.Member, false, GuildWarPhase.None, -1, false, false, GuildWarStep.None, GuildWarResult.NotOfficer)]
    [InlineData(GuildWarAction.Accept, GuildRank.Leader, false, GuildWarPhase.SignUp, 1, false, false, GuildWarStep.None, GuildWarResult.NotFound)]
    [InlineData(GuildWarAction.Accept, GuildRank.Leader, false, GuildWarPhase.Challenged, 0, false, false, GuildWarStep.None, GuildWarResult.NotFound)]
    [InlineData(GuildWarAction.Accept, GuildRank.Officer, false, GuildWarPhase.Challenged, 1, false, false, GuildWarStep.Accept, GuildWarResult.None)]
    [InlineData(GuildWarAction.Decline, GuildRank.Leader, false, GuildWarPhase.Challenged, 0, false, false, GuildWarStep.Withdraw, GuildWarResult.None)]
    [InlineData(GuildWarAction.Decline, GuildRank.Leader, false, GuildWarPhase.Challenged, 0, true, false, GuildWarStep.None, GuildWarResult.NotFound)]
    [InlineData(GuildWarAction.Decline, GuildRank.Leader, false, GuildWarPhase.Challenged, 1, true, false, GuildWarStep.Decline, GuildWarResult.None)]
    // Sign-up: the open list before fitness.
    [InlineData(GuildWarAction.SignUp, GuildRank.Member, false, GuildWarPhase.Fighting, 0, false, true, GuildWarStep.None, GuildWarResult.NotFound)]
    [InlineData(GuildWarAction.SignUp, GuildRank.Member, false, GuildWarPhase.SignUp, 0, false, true, GuildWarStep.None, GuildWarResult.Busy)]
    [InlineData(GuildWarAction.SignUp, GuildRank.Member, false, GuildWarPhase.SignUp, 0, false, false, GuildWarStep.SignUp, GuildWarResult.None)]
    [InlineData(GuildWarAction.Leave, GuildRank.Member, false, GuildWarPhase.Deploying, 0, false, false, GuildWarStep.None, GuildWarResult.NotFound)]
    [InlineData(GuildWarAction.None, GuildRank.Leader, false, GuildWarPhase.None, -1, false, false, GuildWarStep.None, GuildWarResult.NotFound)]
    public void Request_IsTakenOrRefused(
        GuildWarAction action, GuildRank rank, bool closing, GuildWarPhase open, int side, bool named, bool unfit,
        GuildWarStep step, GuildWarResult refusal) =>
        GuildWarRequestRules.Judge(action, rank, closing, open, side, named, unfit).Should().Be((step, refusal));

    [Theory]
    [InlineData(0b0000UL, 0)]
    [InlineData(0b0001UL, 1)]
    [InlineData(0b1011UL, 2)]
    [InlineData(0b1111UL, -1)]
    public void FreeArena_IsTheFirstNobodyTook(ulong taken, int expected) =>
        GuildWarRules.FreeArena(taken, 4).Should().Be(expected);

    [Fact]
    public void OpenWar_IsTheOneOfAGuildUntilItEnds()
    {
        GuildWar war = new(1U, s_a, s_b, 0UL, 30);

        (war.IsOpenFor(s_a), war.IsOpenFor(s_b), war.IsOpenFor(s_c)).Should().Be((true, true, false));
        war.Decline(1UL).Should().BeTrue();
        (war.IsOpenFor(s_a), war.IsOpenFor(s_b)).Should().Be((false, false));
    }

    [Fact]
    public void Pause_HoldsThePair_InBothDirections_ForTenMinutes()
    {
        GuildWarPauses pauses = new();
        DateTimeOffset now = DateTimeOffset.UnixEpoch;
        pauses.Begin(s_a, s_b, now);
        DateTimeOffset end = now.AddSeconds(GuildWarRules.ChallengeCooldownSeconds);

        pauses.Holds(s_b, s_a, end.AddTicks(-1)).Should().BeTrue();
        pauses.Holds(s_a, s_b, end).Should().BeFalse();
        pauses.Holds(s_a, s_c, now).Should().BeFalse();
    }

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(Day - 1L, 0L)]
    [InlineData(Day, Day)]
    [InlineData((5L * Day) + 12_345L, 5L * Day)]
    public void Day_StartsAtMidnightUtc(long moment, long start) =>
        GuildWarDayBook.DayStartUnixMs(moment).Should().Be(start);

    [Fact]
    public void DayBook_CountsOnlyTodaysWarsThatGaveRenown()
    {
        GuildWarDayBook book = new();
        book.Add(new GuildWarDayEntry(s_a, s_b, Day - 1L, 20, 5));
        book.Add(new GuildWarDayEntry(s_c, s_a, Day + 1L, 20, 0));
        book.Add(new GuildWarDayEntry(s_a, s_b, Day + 2L, 0, 0));

        book.Tally(s_a, s_b, Day + 3L).Should().Be(new GuildWarDayTally(0, 0, false));
        book.Tally(s_a, s_c, Day + 3L).Should().Be(new GuildWarDayTally(0, 1, true));
        book.Add(new GuildWarDayEntry(s_b, s_a, Day + 4L, 0, 5));
        book.Tally(s_a, s_b, Day + 5L).Should().Be(new GuildWarDayTally(1, 0, true));
    }
}
