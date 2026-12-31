// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Networking.World.Lifecycle;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client holds of a journey being prepared (ADR-187 D6).</summary>
public sealed class TravelJourneyTests
{
    private readonly List<HudNotice> _told = [];
    private readonly TravelSession _travel;

    public TravelJourneyTests() => _travel = new TravelSession(static () => null, static () => "overworld", _told.Add, static (_, _, _) => { });

    [Fact]
    public void Begun_IsHeld_AndEachNewOneHasASerialOfItsOwn()
    {
        this.Hear(JourneyPhase.Begun, JourneyKind.Waystone, milliseconds: 5000U);
        JourneyView first = _travel.Journey;
        this.Hear(JourneyPhase.Departed, JourneyKind.Waystone);
        this.Hear(JourneyPhase.Begun, JourneyKind.Waystone, milliseconds: 5000U);

        first.Preparing.Should().BeTrue();
        first.Milliseconds.Should().Be(5000U);
        _travel.Journey.Serial.Should().NotBe(first.Serial);
        _told.Should().BeEmpty();
    }

    [Theory]
    [InlineData(JourneyPhase.Departed, false)]
    [InlineData(JourneyPhase.Broken, true)]
    [InlineData(JourneyPhase.Refused, true)]
    public void TheEnd_TakesTheBarDown_AndOnlyAStopIsToldAsOne(JourneyPhase phase, bool told)
    {
        this.Hear(JourneyPhase.Begun, JourneyKind.Recall, milliseconds: 5000U);

        this.Hear(phase, JourneyKind.Recall, phase == JourneyPhase.Departed ? JourneyStop.None : JourneyStop.Struck);

        _travel.Journey.Preparing.Should().BeFalse();
        _told.Count.Should().Be(told ? 1 : 0);
    }

    [Fact]
    public void ARefusalForBusy_LeavesTheRunningOne()
    {
        this.Hear(JourneyPhase.Begun, JourneyKind.Waystone, milliseconds: 5000U);

        this.Hear(JourneyPhase.Refused, JourneyKind.Balloon, JourneyStop.Busy);

        _travel.Journey.Preparing.Should().BeTrue();
        _travel.Journey.Kind.Should().Be(JourneyKind.Waystone);
    }

    [Fact]
    public void Reset_ForgetsTheJourney()
    {
        this.Hear(JourneyPhase.Begun, JourneyKind.Balloon, milliseconds: 2000U);

        _travel.Reset();

        _travel.Journey.Preparing.Should().BeFalse();
    }

    private void Hear(JourneyPhase phase, JourneyKind kind, JourneyStop stop = JourneyStop.None, uint milliseconds = 0U)
    {
        using JourneyChangedEvent packet = new() { Phase = phase, Kind = kind, Stop = stop, Goal = JourneyGoal.Home, Milliseconds = milliseconds };
        _travel.OnJourneyChangedEvent(packet);
    }
}
