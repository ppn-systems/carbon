// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-122 D2: after the respawn the client points back at the dropped gold while it lasts.</summary>
public sealed class DeathLootTrailTests
{
    private const float Tile = 32f;

    private readonly ManualClock _clock = new();

    [Fact]
    public void Respawn_AfterADeathThatDroppedGold_TracksTheSpotOfTheDeath()
    {
        WorldExplorationTracker tracker = new(string.Empty);
        IWorldReadModel world = World("overworld", new Vector2(100f, 200f) * Tile);
        world.Death.View.Returns(new DeathView(DeathCause.Starvation, 0, null, 500L, this.Countdown()));
        tracker.FollowDeath(world, world, world.Death);

        // The respawn moves the player before the death screen closes.
        world.LocalPlayerInterpolatedPosition.Returns(Vector2.Zero);
        tracker.FollowDeath(world, world, world.Death);
        tracker.Map.Way.LootTrail.Should().BeNull("a dead player is not being led anywhere yet");

        world.Death.View.Returns((DeathView?)null);
        tracker.FollowDeath(world, world, world.Death);

        tracker.Map.Way.TryGetTarget(out MapNavigationTarget target).Should().BeTrue();
        (target.TileX, target.TileY, target.SecondsLeft, target.OtherWorldId).Should().Be((100f, 200f, 300, null));
    }

    [Fact]
    public void Respawn_AfterADeathThatDroppedNothing_TracksNothing()
    {
        WorldExplorationTracker tracker = new(string.Empty);
        IWorldReadModel world = World("overworld", new Vector2(100f, 200f) * Tile);
        world.Death.View.Returns(new DeathView(DeathCause.Starvation, 0));
        tracker.FollowDeath(world, world, world.Death);
        world.Death.View.Returns((DeathView?)null);
        tracker.FollowDeath(world, world, world.Death);

        tracker.Map.Way.LootTrail.Should().BeNull();
    }

    [Fact]
    public void Arrival_WithinThreeTiles_EndsTheTrailAndTheTrackedPinComesBack()
    {
        ExploredMap archive = Bound("overworld");
        MapPinEntry pin = archive.Pins.Add(900f, 900f, MapPinIconKind.Star, name: null, activateNavigation: true)!;
        archive.Way.RecordDeath(new Vector2(100f, 200f) * Tile, Tile);
        archive.Way.TrackLoot(new DeathLootTrail("overworld", 100f, 200f, this.Countdown()));
        Target(archive).IsDeathMarker.Should().BeTrue("the gold is what runs out");

        archive.Way.CheckArrival(new Vector2(103.5f, 200f) * Tile, Tile, 5f, out _).Should().BeFalse("3.5 tiles is not there yet");
        archive.Way.CheckArrival(new Vector2(102.9f, 200f) * Tile, Tile, 5f, out _).Should().BeTrue();

        archive.Way.LootTrail.Should().BeNull();
        archive.Way.LastDeathTile.Should().BeNull("the marker is cleared with it");
        Target(archive).Label.Should().Be(pin.Name);
    }

    [Fact]
    public void Arrival_WhileStillOnTheSpotAfterTheRespawn_KeepsTheTrail()
    {
        ExploredMap archive = Bound("overworld");
        archive.Way.TrackLoot(new DeathLootTrail("overworld", 100f, 200f, this.Countdown()));

        // The respawn reply comes before the new position.
        archive.Way.CheckArrival(new Vector2(100f, 200f) * Tile, Tile, 5f, out _).Should().BeFalse();
        archive.Way.LootTrail.Should().NotBeNull();

        archive.Way.CheckArrival(Vector2.Zero, Tile, 5f, out _).Should().BeFalse();
        archive.Way.CheckArrival(new Vector2(100f, 200f) * Tile, Tile, 5f, out _).Should().BeTrue("the player walked back");
    }

    [Fact]
    public void Expiry_EndsTheTrailAndTheTrackedPinComesBack()
    {
        ExploredMap archive = Bound("overworld");
        MapPinEntry pin = archive.Pins.Add(900f, 900f, MapPinIconKind.Star, name: null, activateNavigation: true)!;
        archive.Way.TrackLoot(new DeathLootTrail("overworld", 100f, 200f, this.Countdown()));

        _clock.Advance(TimeSpan.FromSeconds(300));
        archive.Way.CheckArrival(Vector2.Zero, Tile, 5f, out _).Should().BeFalse();

        archive.Way.LootTrail.Should().BeNull();
        Target(archive).Label.Should().Be(pin.Name);
    }

    [Fact]
    public void ClosingTheBanner_DropsOnlyTheTrail()
    {
        ExploredMap archive = Bound("overworld");
        MapPinEntry pin = archive.Pins.Add(900f, 900f, MapPinIconKind.Star, name: null, activateNavigation: true)!;
        archive.Way.TrackLoot(new DeathLootTrail("overworld", 100f, 200f, this.Countdown()));

        archive.Way.Stop();

        Target(archive).Label.Should().Be(pin.Name);
    }

    [Fact]
    public void AnotherWorld_IsNamedAndNeverReached()
    {
        ExploredMap archive = Bound("skyhaven");
        archive.Way.TrackLoot(new DeathLootTrail("overworld", 0f, 0f, this.Countdown()));
        MapNavigationTarget target = Target(archive);

        target.OtherWorldId.Should().Be("overworld");
        archive.Way.CheckArrival(Vector2.Zero, Tile, 5f, out _).Should().BeFalse("the same tile of another world is not the gold");
        MinimapNavigationBanner radar = new();
        radar.DescribeRoute(in target, 0, stackalloc char[48]).ToString()
            .Should().Be(GameText.Format("world_map.in_world", new TextArg("world", GameText.Get("party.world.overworld"))) + "  5:00");
    }

    private static MapNavigationTarget Target(ExploredMap archive)
    {
        archive.Way.TryGetTarget(out MapNavigationTarget target).Should().BeTrue();
        return target;
    }

    private static ExploredMap Bound(string worldId)
    {
        ExploredMap archive = new(string.Empty);
        archive.BindWorld(1UL, "Hero", worldId);
        return archive;
    }

    private static IWorldReadModel World(string worldId, Vector2 position)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.WorldId.Returns(worldId);
        world.ActiveCharacterName.Returns("Hero");
        world.LocalPlayerInterpolatedPosition.Returns(position);
        world.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(11UL)));
        return world;
    }

    private LootCountdown Countdown() => new(_clock, _clock.GetTimestamp(), 300);
}
