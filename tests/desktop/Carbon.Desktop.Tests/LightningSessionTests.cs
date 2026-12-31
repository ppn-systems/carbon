// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The lightning strikes the client shows (ADR-091): a countdown to the server's tick, then a short bolt.</summary>
public sealed class LightningSessionTests
{
    private const int TickRate = 30;

    [Fact]
    public void Warning_CountsDownToTheStrikeTick_LandsOnce_ThenGoes()
    {
        ManualClock clock = new();
        LightningSession session = new(clock, new ServerClock());
        LightningView[] shown = new LightningView[LightningSession.Capacity];

        // The client's latest server time is tick 300; the strike is 30 ticks later.
        using LightningWarningEvent warning = new() { X = 10f, Y = 20f, StrikeTick = 330 };
        session.OnWarning(warning, serverSeconds: 10.0, TickRate);

        session.Copy(shown).Should().Be(1);
        shown[0].Position.Should().Be(new Vector2(10f, 20f));
        shown[0].SecondsToStrike.Should().BeApproximately(1f, 0.001f);
        session.Landed().Count.Should().Be(0U);

        clock.Advance(TimeSpan.FromSeconds(1.1));
        session.Landed().Should().Be((1U, new Vector2(10f, 20f)));
        session.Copy(shown).Should().Be(1);
        shown[0].SecondsToStrike.Should().BeNegative();

        clock.Advance(TimeSpan.FromSeconds(LightningSession.BoltSeconds));
        session.Copy(shown).Should().Be(0);
        session.Landed().Count.Should().Be(1U);
    }

    [Fact]
    public void Warning_WithAStaleServerClock_NeverShowsLongerThanTheRuleSays_AndResetForgetsIt()
    {
        LightningSession session = new(new ManualClock(), new ServerClock());
        LightningView[] shown = new LightningView[1];
        using LightningWarningEvent warning = new() { StrikeTick = 900 };
        session.OnWarning(warning, serverSeconds: 0.0, TickRate);

        session.Copy(shown).Should().Be(1);
        shown[0].SecondsToStrike.Should().Be(LightningWarningEvent.WarningSeconds);

        session.Reset();
        session.Copy(shown).Should().Be(0);
    }
}
