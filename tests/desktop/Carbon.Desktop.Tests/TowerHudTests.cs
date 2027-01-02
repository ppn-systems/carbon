// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Activities.Tower;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Networking.Activities;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of the challenge tower (ADR-095): it shows what the server says and sends intent only.</summary>
public sealed class TowerHudTests
{
    private static readonly TowerView s_progress = new() { HasProgress = true, HighestFloor = 12 };

    [Theory]
    [InlineData(1, true)]
    [InlineData(11, true)]
    [InlineData(10, false)] // not right after a fifth floor
    [InlineData(16, false)] // floor 15 was not passed
    public void TheLargeButton_ClimbsFromAStartFloorOnly(int chosen, bool climbs)
    {
        RectangleF panel = TowerWindowLayout.Panel(1280, 720);
        TowerModalWidget widget = Widget();
        TowerView view = s_progress;
        widget.Follow(in view);
        widget.Choose(chosen);

        TowerClick action = widget.HitTest(in view, in panel, Centre(TowerWindowLayout.Climb(in panel)), out int floor);

        action.Should().Be(climbs ? TowerClick.Enter : TowerClick.None);
        floor.Should().Be(chosen);
    }

    [Fact]
    public void TheWindow_OpensOnTheHighestStart_AndAFloorOfTheDrawnTowerChoosesIt()
    {
        RectangleF panel = TowerWindowLayout.Panel(1280, 720);
        TowerModalWidget widget = Widget();
        TowerView view = s_progress;

        widget.Follow(in view);

        widget.Chosen.Should().Be(11);
        TowerClick action = widget.HitTest(in view, in panel, Centre(TowerWindowLayout.FloorRow(in panel, 0)), out int floor);
        action.Should().Be(TowerClick.Floor);
        floor.Should().Be(widget.TopFloor);
    }

    [Theory]
    [InlineData(0, (int)TowerClick.None)]
    [InlineData(40, (int)TowerClick.Claim)]
    public void TakeAll_IsThereOnlyWhenSomethingWaits(int gold, int expected)
    {
        RectangleF panel = TowerWindowLayout.Panel(1280, 720);
        TowerModalWidget widget = Widget();
        TowerView view = s_progress with { WaitingGold = gold };
        widget.Follow(in view);

        widget.HitTest(in view, in panel, Centre(TowerWindowLayout.Claim(in panel)), out _).Should().Be((TowerClick)expected);
    }

    [Theory]
    [InlineData(1024, 640)]
    [InlineData(1280, 720)]
    [InlineData(2560, 1440)]
    public void TheWindowsParts_NeverOverlap_AndStayInside(int width, int height)
    {
        RectangleF panel = TowerWindowLayout.Panel(width, height);
        RectangleF tower = TowerWindowLayout.Tower(in panel);
        RectangleF waiting = TowerWindowLayout.Waiting(in panel);
        RectangleF chest = TowerWindowLayout.Chest(in panel, waiting: true);
        RectangleF[] parts =
        [
            TowerWindowLayout.Close(in panel), tower, TowerWindowLayout.Up(in panel), TowerWindowLayout.Down(in panel),
            TowerWindowLayout.Best(in panel), TowerWindowLayout.Title(in panel), TowerWindowLayout.Level(in panel),
            TowerWindowLayout.Difficulty(in panel), TowerWindowLayout.Time(in panel), chest, waiting,
            TowerWindowLayout.Reason(in panel), TowerWindowLayout.Climb(in panel),
        ];

        for (int i = 0; i < parts.Length; i++)
        {
            Inside(parts[i], panel).Should().BeTrue($"part {i} stays in the window");
            for (int j = i + 1; j < parts.Length; j++)
            {
                Overlap(parts[i], parts[j]).Should().BeFalse($"parts {i} and {j}");
            }
        }

        Inside(TowerWindowLayout.Claim(in panel), waiting).Should().BeTrue();
        for (int cell = 0; cell < 5; cell++)
        {
            RectangleF held = TowerWindowLayout.Cell(in waiting, TowerWindowLayout.WaitingTop, cell);
            Inside(held, waiting).Should().BeTrue();
            Overlap(held, TowerWindowLayout.Claim(in panel)).Should().BeFalse();
        }

        // With nothing waiting the card takes that room, and still ends above the climb's reason.
        RectangleF tall = TowerWindowLayout.Chest(in panel, waiting: false);
        tall.Height.Should().BeGreaterThan(chest.Height);
        Overlap(tall, TowerWindowLayout.Reason(in panel)).Should().BeFalse();
        for (int mark = 0; mark < TowerWindowLayout.Marks; mark++)
        {
            Inside(TowerWindowLayout.Mark(in chest, mark), chest).Should().BeTrue();
            Overlap(TowerWindowLayout.Mark(in chest, mark), TowerWindowLayout.BagName(TowerWindowLayout.Bag(in chest, 0, 1))).Should().BeFalse();
        }

        // A tenth floor shows its two bags side by side, each with its name under it.
        RectangleF bag = TowerWindowLayout.Bag(in chest, 0, 2);
        RectangleF gemBag = TowerWindowLayout.Bag(in chest, 1, 2);
        foreach (RectangleF cell in (RectangleF[])[bag, gemBag])
        {
            Inside(cell, chest).Should().BeTrue();
            Inside(TowerWindowLayout.BagName(in cell), chest).Should().BeTrue();
        }

        Overlap(TowerWindowLayout.BagName(in bag), TowerWindowLayout.BagName(in gemBag)).Should().BeFalse();
    }

    [Fact]
    public void TheRunDisplay_KeepsItsButtonsAndBarApart()
    {
        RectangleF panel = TowerRunWidget.Panel(1280);
        RectangleF leave = TowerRunWidget.LeaveButton(1280);
        RectangleF skip = TowerRunWidget.SkipButton(1280);
        RectangleF bar = TowerRunWidget.TimeBar(1280);

        Inside(leave, panel).Should().BeTrue();
        Inside(skip, panel).Should().BeTrue();
        Inside(bar, panel).Should().BeTrue();
        (skip.Y - leave.Bottom).Should().BeGreaterThanOrEqualTo(16f, "giving up is not pressed by mistake");
        Overlap(bar, skip).Should().BeFalse();
    }

    [Theory]
    [InlineData(TowerPhase.Fighting, 31, false)]
    [InlineData(TowerPhase.Fighting, 30, true)]
    [InlineData(TowerPhase.Break, 5, false)]
    public void TheTime_TurnsRed_InTheLastSecondsOfAFight(TowerPhase phase, ushort seconds, bool red) =>
        TowerRunWidget.IsHurried(new TowerView { Phase = phase, SecondsLeft = seconds }).Should().Be(red);

    [Theory]
    [InlineData(10, 20, "tower.window.easy")]
    [InlineData(22, 20, "tower.window.even")]
    [InlineData(30, 20, "tower.window.hard")]
    [InlineData(31, 20, "tower.window.deadly")]
    public void Difficulty_IsTheFloorsLevelAgainstTheHerosStage(int level, int stage, string key) =>
        TowerText.DifficultyKey(level, stage).Should().Be(key);

    [Fact]
    public void Session_ShowsTheRunFromPushes_TheProgressFromReplies_AndReportsTheEndOnce()
    {
        List<TowerEndReason> ended = [];
        TowerSession session = new(() => null, ended.Add);
        session.TryView(1UL).Should().BeFalse("offline");

        using TowerChangedEvent progress = new()
        {
            IsReply = true,
            HighestFloor = 10,
            Gold = 150,
            Heights = [new TowerHeightWire { FromFloor = 1 }],
        };
        session.OnStatus(progress);
        session.View.HasProgress.Should().BeTrue();
        session.View.HighestFloor.Should().Be(10);
        session.View.HasWaiting.Should().BeTrue();
        session.View.IsRunning.Should().BeFalse();

        using TowerChangedEvent fight = new() { Phase = TowerPhase.Fighting, Floor = 11, MonstersLeft = 4, SecondsLeft = 180 };
        session.OnStatus(fight);
        session.View.IsRunning.Should().BeTrue();
        session.View.MonstersLeft.Should().Be(4);
        session.View.HighestFloor.Should().Be(10, "a push carries no progress");

        using TowerChangedEvent paid = new() { PaidFloor = 11, Gold = 16, IsHeld = true, Items = [new TowerStackWire { ItemId = 3, Count = 2 }] };
        session.OnStatus(paid);
        session.View.PaidFloor.Should().Be(11);
        session.View.PaidGold.Should().Be(16);
        session.View.PaidIsHeld.Should().BeTrue();
        session.View.Floor.Should().Be(11, "a pay leaves the run alone");
        session.View.Phase.Should().Be(TowerPhase.Fighting);

        using TowerChangedEvent full = new() { IsReply = true, Error = TowerError.Full };
        session.OnStatus(full);
        session.View.Error.Should().Be(TowerError.Full);
        session.View.Floor.Should().Be(11, "a refusal leaves the run alone");

        using TowerChangedEvent end = new() { Phase = TowerPhase.Ended, EndReason = TowerEndReason.TimedOut, Floor = 11 };
        session.OnStatus(end);
        session.View.IsRunning.Should().BeFalse();
        ended.Should().Equal(TowerEndReason.TimedOut);
    }

    private static bool Inside(RectangleF inner, RectangleF outer) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    private static bool Overlap(RectangleF a, RectangleF b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static TowerModalWidget Widget()
    {
        IWorldInventoryView inventory = Substitute.For<IWorldInventoryView>();
        IWorldCombatView combat = Substitute.For<IWorldCombatView>();
        return new TowerModalWidget(Substitute.For<ITowerSession>(), inventory, combat, new ItemCardFactory(combat, inventory));
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width / 2f), rect.Y + (rect.Height / 2f));

    [Theory]
    [InlineData("tower", false)]
    [InlineData("rift", false)]
    [InlineData("warfield", false)]
    [InlineData("overworld", true)]
    public void LeavingSkyhaven_FliesTheAirship_ExceptIntoAnArena(string destination, bool flies)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.WorldId.Returns("skyhaven");
        world.WorldKind.Returns(WorldKind.TownHub);
        world.IsReady.Returns(true);
        using TownFlight flight = new();
        flight.Watch(world, shown: true);

        world.WorldId.Returns(destination);
        world.WorldKind.Returns(WorldKind.Overworld);
        flight.Watch(world, shown: true);

        (flight.Remaining > 0f).Should().Be(flies);

        world.WorldId.Returns("skyhaven");
        world.WorldKind.Returns(WorldKind.TownHub);
        using TownFlight back = new();
        world.WorldId.Returns(destination);
        world.WorldKind.Returns(WorldKind.Overworld);
        back.Watch(world, shown: true);
        world.WorldId.Returns("skyhaven");
        world.WorldKind.Returns(WorldKind.TownHub);
        back.Watch(world, shown: true);

        (back.Remaining > 0f).Should().Be(flies);
    }

    [Fact]
    public void AFlight_AfterALongFrame_StepsAtMostAFifteenthOfASecond()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.WorldId.Returns("skyhaven");
        world.WorldKind.Returns(WorldKind.TownHub);
        world.IsReady.Returns(true);
        using TownFlight flight = new();
        flight.Watch(world, shown: true);
        world.WorldId.Returns("overworld");
        world.WorldKind.Returns(WorldKind.Overworld);
        flight.Watch(world, shown: true);
        float whole = flight.Remaining;

        flight.Step(2f);

        flight.Remaining.Should().BeApproximately(whole - (1f / 15f), 0.0001f);
    }
}
