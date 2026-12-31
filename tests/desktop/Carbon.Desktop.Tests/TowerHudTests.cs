// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Tower;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of the challenge tower (ADR-095): it shows what the server says and sends intent only.</summary>
public sealed class TowerHudTests
{
    private static readonly TowerView s_progress = new() { HasProgress = true, HighestFloor = 10, ClaimedMask = 0b01 };

    [Theory]
    [InlineData(0, (int)TowerClick.Enter, 1)]
    [InlineData(2, (int)TowerClick.Enter, 11)]
    [InlineData(3, (int)TowerClick.None, 0)] // floor 16 needs floor 15 cleared
    public void StartButtons_AskForTheFloorsTheProgressUnlocks(int index, int expected, int floor)
    {
        RectangleF panel = TowerWindowLayout.Panel(1280, 720);
        TowerView view = s_progress;

        TowerClick action = TowerModalWidget.HitTest(in view, in panel, Centre(TowerWindowLayout.Start(in panel, index)), out byte asked);

        action.Should().Be((TowerClick)expected);
        asked.Should().Be((byte)floor);
    }

    [Theory]
    [InlineData(0, (int)TowerClick.None, 0)] // already claimed this week
    [InlineData(1, (int)TowerClick.Claim, 10)]
    [InlineData(2, (int)TowerClick.None, 0)] // not reached
    public void ClaimButtons_AskOnlyForReachedUnpaidMilestones(int index, int expected, int floor)
    {
        RectangleF panel = TowerWindowLayout.Panel(1280, 720);
        TowerView view = s_progress;
        RectangleF row = TowerWindowLayout.Row(in panel, index);

        TowerClick action = TowerModalWidget.HitTest(in view, in panel, Centre(TowerWindowLayout.Claim(in row)), out byte asked);

        action.Should().Be((TowerClick)expected);
        asked.Should().Be((byte)floor);
    }

    [Theory]
    [InlineData(TowerPhase.Fighting, 30, "tower.run.fight")]
    [InlineData(TowerPhase.Break, 29, "tower.run.rest")]
    [InlineData(TowerPhase.Break, 30, "tower.run.top")]
    public void RunPanel_TellsTheTopFromARest(TowerPhase phase, int floor, string key) =>
        TowerRunWidget.StateKey(phase, floor).Should().Be(key);

    [Fact]
    public void Session_ShowsTheRunFromPushes_TheProgressFromReplies_AndReportsTheEndOnce()
    {
        List<TowerEndReason> ended = [];
        TowerSession session = new(() => null, ended.Add);
        session.TryView(1UL).Should().BeFalse("offline");

        using TowerChangedEvent progress = new() { IsReply = true, HighestFloor = 10, ClaimedMask = 1, Rewards = [new TowerRewardWire { Gold = 150, FirstItemId = 1, FirstItemCount = 2 }] };
        session.OnStatus(progress);
        session.View.HasProgress.Should().BeTrue();
        session.View.HighestFloor.Should().Be(10);
        session.View.IsRunning.Should().BeFalse();

        using TowerChangedEvent fight = new() { Phase = TowerPhase.Fighting, Floor = 11, MonstersLeft = 4, SecondsLeft = 180 };
        session.OnStatus(fight);
        session.View.IsRunning.Should().BeTrue();
        session.View.MonstersLeft.Should().Be(4);
        session.View.HighestFloor.Should().Be(10, "a push carries no progress");

        using TowerChangedEvent full = new() { IsReply = true, Error = TowerError.Full };
        session.OnStatus(full);
        session.View.Error.Should().Be(TowerError.Full);
        session.View.Floor.Should().Be(11, "a refusal leaves the run alone");

        using TowerChangedEvent end = new() { Phase = TowerPhase.Ended, EndReason = TowerEndReason.TimedOut, Floor = 11 };
        session.OnStatus(end);
        session.View.IsRunning.Should().BeFalse();
        ended.Should().Equal(TowerEndReason.TimedOut);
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
