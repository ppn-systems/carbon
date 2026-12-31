// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Social.Duels;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the duel's banner shows, from the countdown to the word of the ending.</summary>
public sealed class DuelBoardTests
{
    private const float Frame = 1f / 60f;

    private static readonly DateTimeOffset s_start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Step_Countdown_SaysEachNumberAndTheFightWordExactlyOnce_EvenWhenTheStateComesLateOrTwice()
    {
        DuelBoard board = new();
        List<int> numbers = [];
        int words = 0;
        bool word = false;

        // Three seconds of countdown, the state of the fight half a second late and pushed again each second after.
        for (float t = 0f; t < 6f; t += Frame)
        {
            DuelView duel = t < 3.5f
                ? Duel(DuelPhase.Countdown, s_start.AddSeconds(3))
                : Duel(DuelPhase.Fighting, s_start.AddSeconds(183.5 + (Math.Floor(t - 3.5f) * 0.01)));
            board.Step(duel, null, "hero", 1f, 1f, Frame, s_start.AddSeconds(t));
            if (board.Number != 0 && (numbers.Count == 0 || numbers[^1] != board.Number))
            {
                numbers.Add(board.Number);
            }

            words += board.ShowsFightWord && !word ? 1 : 0;
            word = board.ShowsFightWord;
        }

        numbers.Should().Equal([3, 2, 1]);
        words.Should().Be(1);
    }

    [Fact]
    public void Step_OpponentOutOfView_KeepsTheLastValueAndMarksItStale()
    {
        DuelBoard board = new();
        DuelView duel = Duel(DuelPhase.Fighting, s_start.AddSeconds(180));
        board.Step(duel, null, "hero", 1f, 0.4f, Frame, s_start);
        board.Step(duel, null, "hero", 0.7f, null, Frame, s_start);

        board.Own.Share.Should().Be(0.7f);
        board.Own.Trail.Should().BeGreaterThan(0.7f, "the loss shows as a pale remainder that follows");
        board.Theirs.Share.Should().Be(0.4f);
        board.Theirs.IsStale.Should().BeTrue();
    }

    [Theory]
    [InlineData(DuelResult.Victory)]
    [InlineData(DuelResult.Defeat)]
    [InlineData(DuelResult.Draw)]
    public void Step_AFoughtEnding_StandsUnderTheBannerForItsTimeAndThenTheBannerLeaves(DuelResult result)
    {
        DuelBoard board = new();
        board.Step(Duel(DuelPhase.Fighting, s_start.AddSeconds(180)), null, "hero", 1f, 0.5f, Frame, s_start);
        DuelEnding ending = new(result, s_start.AddSeconds(10));

        float shown = 0f;
        while (board.IsShown && shown < 5f)
        {
            board.Step(null, ending, "hero", 1f, null, Frame, s_start.AddSeconds(10 + shown));
            if (board.IsShown && board.Leaving <= 0f)
            {
                board.Ending.Should().Be(result);
                board.Theirs.Share.Should().Be(0.5f, "the bars stand at their last values");
                board.CanGiveUp.Should().BeFalse();
            }

            shown += Frame;
        }

        shown.Should().BeApproximately(DuelBoard.EndingSeconds + DuelBoard.LeaveSeconds, 0.05f);
    }

    [Fact]
    public void Step_ADuelCalledOff_LeavesWithoutAWord()
    {
        DuelBoard board = new();
        board.Step(Duel(DuelPhase.Countdown, s_start.AddSeconds(3)), null, "hero", 1f, 1f, Frame, s_start);
        board.Step(null, new DuelEnding(DuelResult.Cancelled, s_start), "hero", 1f, 1f, Frame, s_start);

        board.Ending.Should().Be(DuelResult.None);
        board.Number.Should().Be(0);
    }

    [Fact]
    public void Step_AnEndingSaidWhileTheDuelStillShowsAsRunning_IsShownWhenItIsGone()
    {
        DuelBoard board = new();
        DuelView duel = Duel(DuelPhase.Fighting, s_start.AddSeconds(180));
        board.Step(duel, null, "hero", 1f, 1f, Frame, s_start);

        // The frame read the duel before the word of its end arrived, and the word after.
        DuelEnding said = new(DuelResult.Victory, s_start.AddSeconds(9));
        board.Step(duel, said, "hero", 1f, 1f, Frame, s_start);
        board.Step(null, said, "hero", 1f, 1f, Frame, s_start);

        board.Ending.Should().Be(DuelResult.Victory);
    }

    [Fact]
    public void Step_AnOldEnding_IsNotSaidAgainForTheNextDuel()
    {
        DuelBoard board = new();
        DuelEnding old = new(DuelResult.Victory, s_start);
        board.Step(null, old, "hero", 1f, 1f, Frame, s_start);
        board.Step(Duel(DuelPhase.Fighting, s_start.AddSeconds(180)), old, "hero", 1f, 1f, Frame, s_start);
        board.Step(null, old, "hero", 1f, 1f, Frame, s_start);

        board.Ending.Should().Be(DuelResult.None);
    }

    [Fact]
    public void Step_OutsideTheRing_CountsTheSecondsBack_AndNoneInside()
    {
        DuelBoard board = new();
        DuelView inside = Duel(DuelPhase.Fighting, s_start.AddSeconds(180));
        board.Step(inside with { ReturnBy = s_start.AddSeconds(4.2) }, null, "hero", 1f, 1f, Frame, s_start);
        board.ReturnSeconds.Should().Be(5);

        board.Step(inside, null, "hero", 1f, 1f, Frame, s_start);
        board.ReturnSeconds.Should().Be(0);
    }

    private static DuelView Duel(DuelPhase phase, DateTimeOffset endsAt) =>
        new(phase, true, 7UL, "Ann", Vector2.Zero, 384f, s_start, endsAt, null);
}
