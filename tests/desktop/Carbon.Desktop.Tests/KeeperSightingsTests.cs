// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class KeeperSightingsTests
{
    private const float Tile = 32f;

    [Fact]
    public void Look_AKeeperSeen_MarksItsLairOnce()
    {
        ExploredChunks explored = new(new MapChanges());

        KeeperSightings.Look([Seen(RootFireKeeper.ArchetypeId, 100)], Tile, explored).Should().BeTrue();
        KeeperSightings.Look([Seen(RootFireKeeper.ArchetypeId, 100 + KeeperSightings.SameLairTiles)], Tile, explored).Should().BeFalse();
        KeeperSightings.Look([Seen(RootFireKeeper.ArchetypeId, 2000)], Tile, explored).Should().BeTrue();

        explored.Landmarks.Should().HaveCount(2).And.OnlyContain(mark => mark.Type == MapLandmarkKind.KeeperLair);
    }

    [Fact]
    public void Look_AnotherMonster_MarksNothing()
    {
        ExploredChunks explored = new(new MapChanges());

        KeeperSightings.Look([Seen(1, 100)], Tile, explored).Should().BeFalse();

        explored.Landmarks.Should().BeEmpty();
    }

    private static RemoteEntityView Seen(ushort archetype, int tileX) =>
        new(1UL, EntityKind.Monster, "m", new Vector2(tileX * Tile, 0f), Vector2.Zero, 28f, 10f, 10f, archetype);
}
