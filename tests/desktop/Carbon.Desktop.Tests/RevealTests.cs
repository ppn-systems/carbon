// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Gameplay.Input;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.Reveal;
using Carbon.App.Input;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The reveal of a draw (ADR-230 D6, D7): its times, its presses, and that it only pictures what is done.</summary>
[Collection("GameText")]
public sealed class RevealTests
{
    private const float Frame = 1f / 60f;

    private static readonly RevealPrize[] s_five = [new(50, 1), new(10, 24), new(40, 1), new(20, 6), new(30, 2)];

    [Theory]
    [InlineData(1, 2.6f)]
    [InlineData(3, 5f)]
    [InlineData(5, 7f)]
    [InlineData(8, 8f)]
    public void EveryReel_EndsOnItsThing_FromTheLeft_InTime(int count, float longest)
    {
        RevealContent content = Content(count);
        RevealTimeline timeline = new(count, Still: false);

        timeline.Length.Should().BeLessThanOrEqualTo(longest);
        for (int reel = 0; reel < count; reel++)
        {
            int length = timeline.ReelLength(reel);
            timeline.ReelPosition(reel, timeline.StopAt(reel)).Should().Be(length);
            RevealReel.ItemAt(content, reel, length, length, shown: 3).Should().Be(content.Prizes[reel].ItemId);
            if (reel > 0)
            {
                timeline.StopAt(reel).Should().BeGreaterThan(timeline.StopAt(reel - 1));
            }
        }
    }

    [Fact]
    public void TheThings_AreShownByRarity_TheRarestLast()
    {
        RevealContent content = Content(5);

        content.Prizes.ToArray().Should().Equal(
            new RevealPrize(10, 24), new RevealPrize(20, 6), new RevealPrize(30, 2), new RevealPrize(40, 1), new RevealPrize(50, 1));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(5, false)]
    [InlineData(8, false)]
    [InlineData(5, true)]
    public void NoCell_HoldsAThingBeforeItHasStoodOnTheStage_AndTheStageIsNeverEmpty(int count, bool still)
    {
        RevealTimeline timeline = new(count, still);
        for (int reel = 0; reel < count; reel++)
        {
            timeline.LandAt(reel).Should().BeGreaterThan(timeline.StopAt(reel));
            timeline.OnStage(timeline.StopAt(reel)).Should().Be(reel, "it stands on the stage when it stops");
        }

        for (float time = still ? 0f : RevealTimeline.BurstAt; time < timeline.Length; time += Frame)
        {
            timeline.OnStage(time).Should().BeInRange(0, count - 1);
        }
    }

    [Fact]
    public void APress_WhileItRuns_ShowsAll_AndTheNextCloses()
    {
        RevealShow show = Shown(Content(5));
        Run(show, 0.5f);

        show.Press(onRepeat: false);
        show.Step(Frame, Vector2.Zero);

        show.IsRolling.Should().BeFalse();
        show.IsLeaving.Should().BeFalse();
        show.Timeline.OnStage(show.Elapsed).Should().Be(4, "the best is on the stage");
        foreach (RevealPrize prize in s_five)
        {
            show.StillHidden(prize.ItemId).Should().Be(0, "every thing is in its cell");
        }

        show.Press(onRepeat: false);
        Run(show, RevealShow.FadeSeconds + Frame);
        show.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void ThePressThatOpenedTheBag_StillHeld_DoesNotEndTheShow()
    {
        using WindowRecordStage stage = new();
        RevealPresses presses = new();
        stage.Hud.Reveal.Open(7, "source", s_five, []);
        DesktopInputFrame held = default(DesktopInputFrame) with { LeftMouseDown = true, MouseScreenPosition = new Vector2(5f, 5f) };

        _ = presses.Apply(in held, stage.Hud, 1280, 720);

        stage.Hud.Reveal.IsRolling.Should().BeTrue();
    }

    [Fact]
    public void AWaitingDraw_KeepsItsOwnReducedMotion()
    {
        RevealShow show = Shown(Content(1));
        show.Show(new RevealContent(8, "other", s_five.AsSpan(0, 1), Rarity, []), reduceMotion: true);

        show.Escape();
        show.Escape();
        Run(show, RevealShow.FadeSeconds + Frame);

        show.Content!.Source.Should().Be(8);
        show.Timeline.Still.Should().BeTrue();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.5f)]
    [InlineData(4f)]
    public void ShowAll_AtAnyMoment_EndsTheSame(float at)
    {
        RevealShow show = Shown(Content(5));
        Run(show, at);

        show.ShowAll();
        show.Step(Frame, Vector2.Zero);

        show.IsRolling.Should().BeFalse();
        show.IsLeaving.Should().BeFalse();
        for (int reel = 0; reel < 5; reel++)
        {
            show.Timeline.ReelPosition(reel, show.Elapsed).Should().Be(show.Timeline.ReelLength(reel));
        }
    }

    [Fact]
    public void WithReducedMotion_NothingRollsOrShakes()
    {
        RevealShow show = new();
        show.Show(Content(5), reduceMotion: true);
        for (float time = 0f; time < 1f; time += Frame)
        {
            show.Step(Frame, Vector2.Zero);
            show.Timeline.Shake(show.Elapsed, out float aside, out float swell, out _);
            (aside, swell).Should().Be((0f, 0f));
            for (int reel = 0; reel < 5; reel++)
            {
                show.Timeline.ReelLength(reel).Should().Be(0);
                show.Timeline.ReelPosition(reel, show.Elapsed).Should().Be(0f);
            }
        }
    }

    [Fact]
    public void PassingPictures_AreNeverTheThingWon_AndNoneAtAllStillRolls()
    {
        ushort[] passing = [91, 10, 92, 50, 93];
        RevealContent content = Content(2, passing);
        RevealContent bare = Content(2);
        RevealTimeline timeline = new(2, Still: false);
        for (int reel = 0; reel < 2; reel++)
        {
            int length = timeline.ReelLength(reel);
            for (int place = 0; place <= length + 1; place++)
            {
                if (place == length)
                {
                    continue;
                }

                ushort won = content.Prizes[reel].ItemId;
                passing.Should().Contain(RevealReel.ItemAt(content, reel, place, length, shown: 7));
                RevealReel.ItemAt(content, reel, place, length, shown: 7).Should().NotBe(won);
                RevealReel.ItemAt(bare, reel, place, length, shown: 7).Should().NotBe(bare.Prizes[reel].ItemId);
            }

            RevealReel.ItemAt(content, reel, length, length, shown: 7).Should().Be(content.Prizes[reel].ItemId);
        }
    }

    [Fact]
    public void ItGoes_WhenLeftAlone_OrWalkedAwayFrom_ButNotForAStep()
    {
        RevealShow left = Shown(Content(1));
        Run(left, left.Timeline.Length + RevealShow.HoldSeconds + 1f);
        left.IsOpen.Should().BeFalse();

        RevealShow walked = Shown(Content(1));
        walked.Step(Frame, Vector2.Zero);
        walked.Step(Frame, new Vector2(RevealShow.WalkAway - 1f, 0f));
        walked.IsLeaving.Should().BeFalse("the hero may walk while it is shown");
        walked.Step(Frame, new Vector2(RevealShow.WalkAway + 1f, 0f));
        walked.IsLeaving.Should().BeTrue();
    }

    [Fact]
    public void ANewDraw_WaitsForAnother_AndEndsTheRollingOfItsOwnSource()
    {
        RevealShow show = Shown(Content(1));
        show.Step(Frame, Vector2.Zero);
        show.Show(new RevealContent(8, "other", s_five.AsSpan(0, 1), Rarity, []), reduceMotion: false);
        show.IsRolling.Should().BeTrue("a draw of another source waits");

        show.Show(Content(1), reduceMotion: false);

        show.IsRolling.Should().BeFalse();
    }

    [Fact]
    public void TheButtonOfTheNextDraw_Asks_AndEnterAloneDoesNot()
    {
        Again again = new();
        RevealShow show = Shown(new RevealContent(7, "source", s_five, Rarity, [], again));
        show.Press(onRepeat: true);
        again.Asked.Should().Be(0, "nothing is asked for while things are still coming");
        show.ShowAll();

        show.Press(onRepeat: true);

        again.Asked.Should().Be(1);
        show.IsLeaving.Should().BeFalse();
    }

    [Fact]
    public void ThePressThatCloses_DoesNothingInTheWorld_AndTheHeroStillWalks()
    {
        using WindowRecordStage stage = new();
        stage.Hud.Reveal.Open(7, "source", s_five.AsSpan(0, 1), []);
        RevealPresses presses = new();
        DesktopInputFrame press = default(DesktopInputFrame) with
        {
            LeftClickPressed = true,
            LeftMouseDown = true,
            MoveDirection = Vector2.UnitX,
            MouseScreenPosition = new Vector2(5f, 5f),
        };

        DesktopInputFrame skip = presses.Apply(in press, stage.Hud, 1280, 720);
        DesktopInputFrame held = press with { LeftClickPressed = false };
        _ = presses.Apply(in held, stage.Hud, 1280, 720);
        DesktopInputFrame up = default;
        _ = presses.Apply(in up, stage.Hud, 1280, 720);
        stage.Hud.Reveal.Show.ShowAll();
        DesktopInputFrame close = presses.Apply(in press, stage.Hud, 1280, 720);
        DesktopInputFrame still = presses.Apply(in held, stage.Hud, 1280, 720);

        skip.LeftClickPressed.Should().BeFalse();
        close.LeftClickPressed.Should().BeFalse();
        close.LeftMouseDown.Should().BeFalse();
        still.LeftMouseDown.Should().BeFalse("the press stays the reveal's until the button is let go");
        close.MoveDirection.Should().Be(Vector2.UnitX);
        stage.Hud.Reveal.TakesPresses.Should().BeFalse();
    }

    [Fact]
    public void TabWalksTheButtons_AndEnterAsksForTheNext_OnlyFromItsButton()
    {
        using WindowRecordStage stage = new();
        Again again = new();
        HudReveal reveal = stage.Hud.Reveal;
        reveal.Open(7, "source", s_five.AsSpan(0, 1), [], again);
        DesktopInputFrame enter = default(DesktopInputFrame) with { ConfirmPressed = true };
        DesktopInputFrame tab = default(DesktopInputFrame) with { ChatTabPressed = true };

        RevealPresses.ApplyKeys(in enter, stage.Hud, stage.State).ConfirmPressed.Should().BeFalse("Enter is the reveal's");
        reveal.Show.IsRolling.Should().BeFalse();
        reveal.Focus.Should().Be(-1);

        RevealPresses.ApplyKeys(in tab, stage.Hud, stage.State).ChatTabPressed.Should().BeFalse();
        _ = RevealPresses.ApplyKeys(in tab, stage.Hud, stage.State);
        reveal.Focus.Should().Be(1);
        _ = RevealPresses.ApplyKeys(in enter, stage.Hud, stage.State);

        again.Asked.Should().Be(1);
        reveal.Show.IsLeaving.Should().BeFalse();
    }

    [Fact]
    public void Enter_WithoutAFocusedButton_ClosesAndSpendsNothing()
    {
        using WindowRecordStage stage = new();
        Again again = new();
        stage.Hud.Reveal.Open(7, "source", s_five.AsSpan(0, 1), [], again);

        stage.Hud.Reveal.Confirm();
        stage.Hud.Reveal.Confirm();

        again.Asked.Should().Be(0);
        stage.Hud.Reveal.Show.IsLeaving.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSlots_ShowNothingOfAThing_BeforeItHasLanded(bool hadSome)
    {
        using WindowRecordStage stage = new();
        Slots slots = new();
        if (hadSome)
        {
            slots.Held[1] = new ItemSlot(10, 3);
        }

        RevealVeil veil = new(slots, stage.Hud.Reveal);
        veil.Remember();

        // The first thing joins a stack or starts one; the second takes a slot of its own.
        slots.Held[1] = new ItemSlot(10, (hadSome ? 3 : 0) + 24);
        slots.Held[12] = new ItemSlot(50, 1);
        veil.MarkArrivals();
        stage.Hud.Reveal.Open(7, "source", s_five.AsSpan(0, 2), []);
        RevealShow show = stage.Hud.Reveal.Show;
        int first = show.Content!.Prizes[0].ItemId == 10 ? 0 : 1;

        for (float time = 0f; time < show.Timeline.Length; time += Frame)
        {
            show.Step(Frame, Vector2.Zero);
            bool landed = show.Elapsed >= show.Timeline.LandAt(first);
            veil.GetInventorySlot(1).Quantity.Should().Be((hadSome ? 3 : 0) + (landed ? 24 : 0));
            veil.GetInventorySlot(12).Quantity.Should().Be(show.Elapsed >= show.Timeline.LandAt(1 - first) ? 1 : 0);
        }

        slots.Held[1].Quantity.Should().Be((hadSome ? 3 : 0) + 24, "only the drawing holds anything back");
    }

    [Fact]
    public void ShowAll_AndClosing_LeaveNothingHidden()
    {
        RevealShow all = Shown(Content(5));
        RevealShow closed = Shown(Content(5));
        Run(all, 0.5f);
        Run(closed, 0.5f);
        all.StillHidden(10).Should().Be(24);

        all.ShowAll();
        closed.ShowAll();
        closed.Press(onRepeat: false);

        foreach (RevealPrize prize in s_five)
        {
            all.StillHidden(prize.ItemId).Should().Be(0);
            closed.StillHidden(prize.ItemId).Should().Be(0);
        }
    }

    [Fact]
    public void ANewStackBesideAnOldOne_IsTheOneHidden_UntilItIsClosedEarly()
    {
        using WindowRecordStage stage = new();
        Slots slots = new();
        slots.Held[2] = new ItemSlot(10, 3);
        RevealVeil veil = new(slots, stage.Hud.Reveal);
        veil.Remember();
        slots.Held[1] = new ItemSlot(10, 24);
        veil.MarkArrivals();
        stage.Hud.Reveal.Open(7, "source", s_five.AsSpan(1, 1), []);
        ItemSlot[] drawn = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

        veil.CopyInventorySlots(drawn);
        drawn[1].IsEmpty.Should().BeTrue();
        drawn[2].Quantity.Should().Be(3, "what was held before stays");

        stage.Hud.Reveal.Clear();
        veil.CopyInventorySlots(drawn);
        drawn[1].Quantity.Should().Be(24);
    }

    [Fact]
    public void MoreThingsThanItShows_AreCut_AndStayInTime()
    {
        RevealContent content = Content(9);

        content.Prizes.Length.Should().Be(RevealContent.MostPrizes);
        new RevealTimeline(content.Prizes.Length, Still: false).Length.Should().BeLessThanOrEqualTo(RevealTimeline.MostSeconds);
    }

    [Fact]
    public void TheJumpKey_IsTheRevealsWhileThingsComeAndTheGamesAfter()
    {
        using WindowRecordStage stage = new();
        stage.Hud.Reveal.Open(7, "source", s_five.AsSpan(0, 1), []);
        DesktopInputFrame jump = default(DesktopInputFrame) with { JumpPressed = true };

        RevealPresses.ApplyKeys(in jump, stage.Hud, stage.State).JumpPressed.Should().BeFalse();
        stage.Hud.Reveal.IsRolling.Should().BeFalse();
        RevealPresses.ApplyKeys(in jump, stage.Hud, stage.State).JumpPressed.Should().BeTrue();
    }

    private static byte Rarity(ushort item) => (byte)((item / 10) - 1);

    // The first `count` of the five, repeated past five.
    private static RevealContent Content(int count, ushort[]? passing = null)
    {
        List<RevealPrize> prizes = [];
        for (int i = 0; i < count; i++)
        {
            prizes.Add(count == 2 ? s_five[i] : s_five[i % s_five.Length]);
        }

        return new RevealContent(7, "source", prizes.ToArray(), Rarity, passing ?? []);
    }

    private static RevealShow Shown(RevealContent content)
    {
        RevealShow show = new();
        show.Show(content, reduceMotion: false);
        return show;
    }

    private static void Run(RevealShow show, float seconds)
    {
        for (float time = 0f; time < seconds; time += Frame)
        {
            show.Step(Frame, Vector2.Zero);
        }
    }

    private sealed class Slots : IWorldInventoryView
    {
        public ItemSlot[] Held { get; } = new ItemSlot[PlayerInventoryLayout.TotalCapacity];

        public SyncedItemCatalog Items { get; } = new();

        public SyncedFoodCatalog Foods { get; } = new();

        public byte SelectedHotbarSlot => 0;

        public void CopyInventorySlots(Span<ItemSlot> destination) => this.Held.CopyTo(destination);
    }

    private sealed class Again : IRevealRepeat
    {
        public int Asked { get; private set; }

        public bool CanRepeat => true;

        public void Repeat() => this.Asked++;
    }
}
