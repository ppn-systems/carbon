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
        using ChargeLitEvent lit = new() { FromX = 1f, FromY = 2f, X = 10f, Y = 20f, ReachTiles = 2f, BlastTick = 390 };

        // The client's latest server time is tick 300; the blast is 90 ticks later.
        session.OnLit(lit, serverSeconds: 10.0, TickRate);

        session.Copy(shown).Should().Be(1);
        shown[0].From.Should().Be(new Vector2(1f, 2f));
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
    public void Reset_ForgetsEveryCharge()
    {
        ChargeSession session = new(new ManualClock(), new ServerClock());
        using ChargeLitEvent lit = new() { BlastTick = 90 };
        session.OnLit(lit, serverSeconds: 0.0, TickRate);

        session.Reset();

        session.Copy(new ChargeView[1]).Should().Be(0);
    }
}
