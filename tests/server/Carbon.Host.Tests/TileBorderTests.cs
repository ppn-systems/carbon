// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Which tile the server takes a position on a border to be on, west and north of the origin too.</summary>
public sealed class TileBorderTests
{
    private const float Tile = 32f;

    [Theory]
    [InlineData(-96f, true)]
    [InlineData(-96.001f, false)]
    [InlineData(-64.001f, true)]
    [InlineData(-64f, false)]
    public void SpikeTrap_BitesOnlyOnItsOwnTile(float coordinate, bool onIt)
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        world.Chunks.Buildings.ForcePlaceStructure(-3, -3, StructureKind.SpikeTrap);
        TrapField traps = new(world.Chunks.Buildings, StructureCatalog.LoadEmbedded(), Tile);

        traps.TryGetAt(new Vector2(coordinate, coordinate), out _, out _, out _).Should().Be(onIt);
    }

    [Theory]
    [InlineData(-6400f, -200)]
    [InlineData(-6400.001f, -201)]
    public void ChasingMonster_BreaksTheWallNextToTheTileItStandsOn(float x, int standsOn)
    {
        AuthoritativeWorld world = TestWorld.Create(new RecordingOutboundSink());
        BuildingGrid buildings = world.Chunks.Buildings;
        buildings.ForcePlaceStructure(standsOn + 1, -300, StructureKind.WoodWall);
        WorldSimulation simulation = world.Simulation;
        Vector2 at = new(x, -9600f);
        Entity monster = simulation.SpawnNetworkEntity(9_001UL, at, 7f);
        Entity prey = simulation.SpawnNetworkEntity(9_002UL, at + new Vector2(200f, 0f), 7f);
        simulation.Entities.SetComponent(monster, default(AiBrainComponent) with { State = AiState.Chase, TargetEntity = prey });
        buildings.TryGetStructure(standsOn + 1, -300, out StructureTile before).Should().BeTrue();

        new SiegeBreaking(simulation, buildings, world.Features.Strikes, Tile)
            .Break(new NpcActorProfile(EntityKind.Monster, 1, "Wolf", 1, at, 10f, 10f, 7f, 20f, 0UL), monster, at);

        buildings.TryGetStructure(standsOn + 1, -300, out StructureTile after).Should().BeTrue();
        after.CurrentDurability.Should().BeLessThan(before.CurrentDurability);
    }

    [Theory]
    [InlineData(-96f, -3, -4)]
    [InlineData(-96.001f, -4, -3)]
    public void DroppedStack_RestsOnOneTileOnly(float coordinate, int restsOn, int beside)
    {
        WorldSimulation simulation = new(20);
        GroundLootRig loot = new(simulation, TestTables.Of(ItemRules.LoadShippedDefaults(), null), new NetworkIds(5_000UL), TestClock.At(100UL));

        loot.Drops.Spawn(new Vector2(coordinate, coordinate), new ItemSlot(StarterGameCatalog.WoodLog, 1));

        loot.Book.HasLootAtTile(restsOn, restsOn, Tile).Should().BeTrue();
        loot.Book.HasLootAtTile(beside, beside, Tile).Should().BeFalse();
    }
}
