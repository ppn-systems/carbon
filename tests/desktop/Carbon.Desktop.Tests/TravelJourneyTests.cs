// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Networking.Session;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Shrines.S2C;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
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

    [Fact]
    public async Task PartingOfAJourney_ForgetsThePreparation_AndKeepsTheWaystonesAndShrines()
    {
        MultiplayerSession client = new(new ServerOptions(), TestMachine.Paths());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        TravelSession travel = client.Feature<TravelSession>();
        using ListWaystonesReply waystones = new() { Status = OpStatus.Ok, TileX = 4, TileY = 5, Destinations = [] };
        using ShrineChangedEvent shrines = new() { Used = [new ShrineTileWire { TileX = 1, TileY = 2 }] };
        using JourneyChangedEvent begun = new() { Phase = JourneyPhase.Begun, Kind = JourneyKind.Recall, Milliseconds = 5000U };
        travel.OnListWaystonesReply(waystones);
        travel.OnShrineChangedEvent(shrines);
        travel.OnJourneyChangedEvent(begun);
        WaystoneView listed = travel.Waystones;
        ShrineView used = travel.Shrines;

        client.PartingList.Part(new Departure(Partings.Journey, "cave_1"));

        travel.Journey.Preparing.Should().BeFalse();
        travel.Waystones.Should().Be(listed);
        travel.Shrines.Should().Be(used);
    }

    private void Hear(JourneyPhase phase, JourneyKind kind, JourneyStop stop = JourneyStop.None, uint milliseconds = 0U)
    {
        using JourneyChangedEvent packet = new() { Phase = phase, Kind = kind, Stop = stop, Goal = JourneyGoal.Home, Milliseconds = milliseconds };
        _travel.OnJourneyChangedEvent(packet);
    }
}
