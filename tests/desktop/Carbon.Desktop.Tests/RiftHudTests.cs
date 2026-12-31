// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Rift;
using Carbon.Maps.Tower;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rift on the client (ADR-106): what the server says, and what a click in the window asks for.</summary>
public sealed class RiftHudTests
{
    private static RectangleF Panel => RiftWindowLayout.Panel(1280, 720);

    [Theory]
    [InlineData(1, 3, "rift.run.clock")]
    [InlineData(4, 1, "rift.run.clock")]
    [InlineData(3, 0, "rift.run.room_cleared")]
    [InlineData(4, 0, "rift.run.rift_cleared")]
    public void RunPanel_SaysWhatWasCleared_WhenNoMonsterIsLeft(int room, int monsters, string key) =>
        RiftRunWidget.ClockKey(room, monsters).Should().Be(key);

    [Fact]
    public void Status_AnOfferThenARun_EachBringsTheWindowUpOnce()
    {
        RiftView view = default;
        view = Apply(view, p => Offer(p, seconds: 30));
        uint offered = view.Prompt;
        view = Apply(view, p => Offer(p, seconds: 29));

        offered.Should().Be(1U);
        view.Prompt.Should().Be(offered, "the countdown is not a new offer");
        view.Member(1).Should().Be("Binh");

        view = Apply(view, p => { p.Phase = RiftPhase.Run; p.Room = 1; p.MaxTier = 0; p.MemberCount = 2; p.Member0 = "An"; p.Member1 = "Binh"; });
        view.IsRunning.Should().BeTrue();
        view.MaxTier.Should().Be(1, "a run push does not carry the player's limits");

        view = Apply(view, p => { p.Phase = RiftPhase.Ended; p.EndReason = RiftEndReason.Completed; p.Gold = 195; });
        view.Prompt.Should().Be(offered + 1U);
        view.Gold.Should().Be(195);
    }

    [Fact]
    public void Status_ACompletedRun_CarriesItsItems_AndTheNextOfferDoesNot()
    {
        RiftView view = Apply(default, p => Offer(p, seconds: 30));
        view = Apply(view, p => { p.Phase = RiftPhase.Run; p.Room = 1; });

        view = Apply(view, p => { p.Phase = RiftPhase.Ended; p.EndReason = RiftEndReason.Completed; p.Shards = 5; p.Scrolls = 1; p.ItemsMailed = true; });

        (view.Shards, view.Scrolls, view.ItemsMailed).Should().Be((5, 1, true));
        view = Apply(view, p => Offer(p, seconds: 30));
        (view.Shards, view.Scrolls, view.ItemsMailed).Should().Be((0, 0, false));
    }

    [Fact]
    public void Status_ARefusal_KeepsTheOfferOnScreen()
    {
        RiftView view = Apply(default, p => Offer(p, seconds: 30));

        view = Apply(view, p => { p.IsReply = true; p.Error = RiftError.TierLocked; });

        view.Phase.Should().Be(RiftPhase.Offer);
        view.Error.Should().Be(RiftError.TierLocked);
    }

    [Fact]
    public void Status_AClosedOffer_DoesNotPopUpAResult()
    {
        RiftView view = Apply(default, p => Offer(p, seconds: 30));

        view = Apply(view, p => { p.Phase = RiftPhase.Ended; p.EndReason = RiftEndReason.Cancelled; });

        view.Phase.Should().Be(RiftPhase.Ended);
        view.Prompt.Should().Be(1U);
    }

    [Fact]
    public void Window_AtTheKeeper_StepsTheTierWithinTheLimit()
    {
        RiftView view = new() { HasProgress = true, MaxTier = 3 };
        RectangleF panel = Panel;

        RiftModalWidget.ChosenTier(in view, 0).Should().Be(3, "the highest open tier is offered first");
        RiftModalWidget.HitTest(in view, in panel, Centre(RiftWindowLayout.TierUp(in panel)), 0, mayOpen: true).Should().Be(RiftWindowAction.None);
        RiftModalWidget.HitTest(in view, in panel, Centre(RiftWindowLayout.TierDown(in panel)), 0, mayOpen: true).Should().Be(RiftWindowAction.TierDown);
        RiftModalWidget.HitTest(in view, in panel, Centre(RiftWindowLayout.Primary(in panel)), 2, mayOpen: true).Should().Be(RiftWindowAction.Open);
    }

    [Fact]
    public void Window_InAnOffer_AgreesOnlyOnceAndOnlyWithinTheLimit()
    {
        RectangleF panel = Panel;
        Vector2 agree = Centre(RiftWindowLayout.Agree(in panel));
        RiftView asked = new() { Phase = RiftPhase.Offer, Tier = 2, MaxTier = 2, SelfIndex = 1, AgreedMask = 0b01 };
        RiftView agreed = asked with { AgreedMask = 0b11 };
        RiftView locked = asked with { Tier = 4 };

        RiftModalWidget.HitTest(in asked, in panel, agree, 0, mayOpen: true).Should().Be(RiftWindowAction.Agree);
        RiftModalWidget.HitTest(in agreed, in panel, agree, 0, mayOpen: true).Should().Be(RiftWindowAction.None);
        RiftModalWidget.HitTest(in locked, in panel, agree, 0, mayOpen: true).Should().Be(RiftWindowAction.None);
        RiftModalWidget.HitTest(in asked, in panel, Centre(RiftWindowLayout.Decline(in panel)), 0, mayOpen: true).Should().Be(RiftWindowAction.Decline);
    }

    [Fact]
    public void Arena_IsLitByTorchesInsideIt_WithOrWithoutARun_AndNothingElsewhere()
    {
        (int x, int y) = RiftArenaLayout.GetOrigin(2, 1);
        Vector2 inRoom = new((x + 10) * 32f, (y + 10) * 32f);
        Span<(int Tx, int Ty)> torches = stackalloc (int, int)[ArenaTorches.Count];

        ArenaTorches.CopyTorches(UndergroundPlace.RiftRoom, inRoom, 32f, torches).Should().Be(ArenaTorches.Count);
        foreach ((int tx, int ty) in torches)
        {
            RiftArenaLayout.TryGetRoom(tx, ty, out int zone, out int room).Should().BeTrue();
            (zone, room).Should().Be((2, 1));
        }

        (int towerX, int towerY) = TowerArenaLayout.GetOrigin(5);
        Vector2 onFloor = new((towerX + 10) * 32f, (towerY + 10) * 32f);
        ArenaTorches.CopyTorches(UndergroundPlace.TowerArena, onFloor, 32f, torches).Should().Be(ArenaTorches.Count);
        ArenaTorches.CopyTorches(UndergroundPlace.Cave, inRoom, 32f, torches).Should().Be(0);
        ArenaTorches.CopyTorches(UndergroundPlace.RiftRoom, new Vector2(-64f, -64f), 32f, torches).Should().Be(0);
    }

    [Theory]
    [InlineData(0b00, 0b00, 0)]
    [InlineData(0b10, 0b00, 1)]
    [InlineData(0b01, 0b10, 2)]
    [InlineData(0b10, 0b10, 1)]
    public void RunPanel_ListsOnlyMembersDownOrAway(int down, int away, int rows)
    {
        RiftView run = Apply(default, p => { p.Phase = RiftPhase.Run; p.MemberCount = 2; p.DownMask = (byte)down; p.AwayMask = (byte)away; });

        BitOperations.PopCount((uint)RiftRunCardLayout.FallenMask(in run)).Should().Be(rows);
    }

    [Fact]
    public void The_rift_card_is_one_line_until_asked()
    {
        RiftView run = Apply(default, p => Run(p, down: 0b00));
        RectangleF shut = RiftRunCardLayout.Panel(1280, in run, open: false, top: 14f);

        (shut.Width, shut.Height).Should().Be((RiftRunCardLayout.Width, RiftRunCardLayout.LineHeight));
        RiftRunCardLayout.IsOpen(1280, in run, wasOpen: false, asking: false, cursor: null, top: 14f).Should().BeFalse();
        RiftRunCardLayout.IsOpen(1280, in run, false, false, new Vector2(10f, 10f), 14f).Should().BeFalse();
        RiftRunCardLayout.IsOpen(1280, in run, false, false, Centre(shut), 14f).Should().BeTrue("the cursor rests on it");
        RiftRunCardLayout.IsOpen(1280, in run, false, asking: true, null, 14f).Should().BeTrue("it asks whether to leave");

        RectangleF open = RiftRunCardLayout.Panel(1280, in run, open: true, top: 14f);
        RectangleF leave = RiftRunCardLayout.LeaveButton(in open);
        RiftRunCardLayout.IsOpen(1280, in run, wasOpen: true, false, Centre(leave), 14f).Should().BeTrue("it stays open down to its button");
    }

    [Fact]
    public void The_rift_card_takes_a_second_line_when_a_member_falls()
    {
        RiftView run = Apply(default, p => Run(p, down: 0b01));

        RiftRunCardLayout.Panel(1280, in run, open: false, top: 14f).Height
            .Should().Be(RiftRunCardLayout.LineHeight + RiftRunCardLayout.FallenHeight);
    }

    [Fact]
    public void Pose_TheOwnCharacterLiesDown_UntilItIsRaised()
    {
        RiftView view = Apply(default, p => Run(p, down: 0b00));
        view.IsSelfDown.Should().BeFalse();

        view = Apply(view, p => Run(p, down: 0b01));
        view.IsSelfDown.Should().BeFalse("the other member fell, not this one");

        view = Apply(view, p => Run(p, down: 0b10));
        view.IsSelfDown.Should().BeTrue();

        Apply(view, p => Run(p, down: 0b00)).IsSelfDown.Should().BeFalse("it was raised");
        Apply(view, p => { p.Phase = RiftPhase.Ended; p.EndReason = RiftEndReason.TimedOut; p.DownMask = 0b10; p.SelfIndex = 1; })
            .IsSelfDown.Should().BeFalse("a run that ended stands everyone up");
        Apply(default, p => Run(p, down: 0b10)).IsSelfDown.Should().BeTrue("the first push after a reconnect says so");
    }

    [Fact]
    public void Pose_WithoutADeathScreen_TheRiftStillLaysTheCharacterDown()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        WorldActorRenderer.IsLocalFallen(world.Own()).Should().BeFalse();

        world.Rift.View.Returns(Apply(default, p => Run(p, down: 0b10)));

        WorldActorRenderer.IsLocalFallen(world.Own()).Should().BeTrue();
    }

    private static void Run(RiftChangedEvent packet, byte down)
    {
        packet.Phase = RiftPhase.Run;
        packet.MemberCount = 2;
        packet.SelfIndex = 1;
        packet.DownMask = down;
    }

    private static RiftView Apply(RiftView view, Action<RiftChangedEvent> fill)
    {
        using RiftChangedEvent packet = new();
        fill(packet);
        return RiftSession.Apply(in view, packet);
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width / 2f), rect.Y + (rect.Height / 2f));

    private static void Offer(RiftChangedEvent packet, ushort seconds)
    {
        packet.Phase = RiftPhase.Offer;
        packet.Tier = 1;
        packet.SecondsLeft = seconds;
        packet.MaxTier = 1;
        packet.MemberCount = 2;
        packet.Member0 = "An";
        packet.Member1 = "Binh";
    }
}
