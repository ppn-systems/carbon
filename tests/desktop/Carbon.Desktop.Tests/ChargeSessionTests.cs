// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player.Activities;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The charges the client shows (ADR-228 D10): a fuse to the server's tick, then a while of smoke.</summary>
public sealed class ChargeSessionTests
{
    private const int TickRate = 30;

    [Fact]
    public void ALitCharge_CountsDownToItsBlastTick_IsKeptForItsSmoke_ThenGoes()
    {
        ManualClock clock = new();
        ChargeSession session = new(clock, new ServerClock());
        ChargeView[] shown = new ChargeView[ChargeSession.Capacity];
        using ChargeLitEvent lit = new() { X = 10f, Y = 20f, ReachTiles = 2f, BlastTick = 390 };

        // The client's latest server time is tick 300; the blast is 90 ticks later.
        session.OnLit(lit, serverSeconds: 10.0, TickRate);

        session.Copy(shown).Should().Be(1);
        shown[0].At.Should().Be(new Vector2(10f, 20f));
        shown[0].ReachTiles.Should().Be(2f);
        shown[0].SecondsToBlast.Should().BeApproximately(3f, 0.001f);

        clock.Advance(TimeSpan.FromSeconds(3.5));
        session.Copy(shown).Should().Be(1);
        shown[0].SecondsToBlast.Should().BeNegative();

        clock.Advance(TimeSpan.FromSeconds(ChargeSession.AfterSeconds));
        session.Copy(shown).Should().Be(0);
    }

    [Fact]
    public void TheOwnCharge_IsKnownByTheTileAskedFor_AndBurnsUntilItsBlast()
    {
        ManualClock clock = new();
        ChargeSession session = new(clock, new ServerClock(clock));
        using ChargeLitEvent own = new() { X = 80f, Y = 16f, BlastTick = 90 };

        session.Asked(new Vector2(80f, 16f));
        session.OnLit(own, serverSeconds: 0.0, TickRate);
        session.IsOwnBurning.Should().BeTrue();

        clock.Advance(TimeSpan.FromSeconds(3.1));
        session.IsOwnBurning.Should().BeFalse();
    }

    [Fact]
    public void AFriendsChargeBesideOnesOwn_DoesNotCountAsOnesOwn()
    {
        ManualClock clock = new();
        ChargeSession session = new(clock, new ServerClock(clock));
        using ChargeLitEvent friends = new() { X = 112f, Y = 16f, BlastTick = 300 };
        using ChargeLitEvent own = new() { X = 80f, Y = 16f, BlastTick = 90 };

        session.Asked(new Vector2(80f, 16f));
        session.OnLit(friends, serverSeconds: 0.0, TickRate);
        session.IsOwnBurning.Should().BeFalse("it lies on the tile beside the one asked for");
        session.OnLit(own, serverSeconds: 0.0, TickRate);
        session.OnLit(friends, serverSeconds: 0.0, TickRate);
        clock.Advance(TimeSpan.FromSeconds(3.1));

        session.IsOwnBurning.Should().BeFalse("the friend's longer fuse is not the own one");
    }

    [Fact]
    public void ASecondPressBeforeTheWordOfTheFirst_DoesNotUnmakeIt()
    {
        ManualClock clock = new();
        ChargeSession session = new(clock, new ServerClock(clock));
        using ChargeLitEvent first = new() { X = 80f, Y = 16f, BlastTick = 90 };

        session.Asked(new Vector2(80f, 16f));
        session.Asked(new Vector2(16f, 16f));
        session.OnLit(first, serverSeconds: 0.0, TickRate);

        session.IsOwnBurning.Should().BeTrue();
    }

    [Fact]
    public void AChargeNobodyAskedForHere_OrAskedForLongAgo_IsNotTheOwn()
    {
        ManualClock clock = new();
        ChargeSession session = new(clock, new ServerClock(clock));
        using ChargeLitEvent lit = new() { X = 80f, Y = 16f, BlastTick = 900 };
        session.OnLit(lit, serverSeconds: 0.0, TickRate);
        session.IsOwnBurning.Should().BeFalse();

        // Asked and refused: a friend who sets one there later has not answered it.
        session.Asked(new Vector2(80f, 16f));
        clock.Advance(TimeSpan.FromSeconds(2.5));
        session.OnLit(lit, serverSeconds: 0.0, TickRate);

        session.IsOwnBurning.Should().BeFalse();
    }

    [Fact]
    public void TheServersTime_RunsOnFromItsLastWord_ForHalfASecondAtMost()
    {
        ManualClock clock = new();
        ServerClock server = new(clock) { Time = 10.0 };

        clock.Advance(TimeSpan.FromSeconds(0.2));
        server.Now.Should().BeApproximately(10.2, 0.001);
        server.Advance(9.0);
        server.Now.Should().BeApproximately(10.2, 0.001, "an older packet says nothing new");
        clock.Advance(TimeSpan.FromSeconds(5));
        server.Now.Should().BeApproximately(10.5, 0.001);
    }

    [Fact]
    public void Reset_ForgetsEveryCharge()
    {
        ChargeSession session = new(new ManualClock(), new ServerClock());
        using ChargeLitEvent lit = new() { BlastTick = 90 };
        session.OnLit(lit, serverSeconds: 0.0, TickRate);

        session.Reset();

        session.Copy(new ChargeView[1]).Should().Be(0);
    }
}
