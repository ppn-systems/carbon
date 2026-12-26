// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.AI.Tests;

/// <summary>A monster on a high bank and a target on the deck of a bridge (ADR-049).</summary>
public sealed class AiDeckSightTests
{
    private const float Tile = 32f;
    private const int Row = 8;

    [Fact]
    public void Aggro_FromTheBank_SeesTheTargetOnTheDeck()
    {
        (WorldSimulation world, Entity mob, Entity prey) = Scene(bankHeight: 1, preyColumn: 6, startRow: Row, chasing: false);

        Step(world, 1);

        world.Entities.GetComponent<AiBrainComponent>(mob).TargetEntity.Should().Be(prey);
    }

    [Fact]
    public void Chase_OverABridgeBesideTheStraightWayAcrossTwoSteps_ReachesTheTarget()
    {
        (WorldSimulation world, Entity mob, Entity prey) = Scene(bankHeight: 2, preyColumn: 12, startRow: Row - 5, chasing: true);

        Step(world, 450);

        Vector2.Distance(world.Entities.GetTransform(mob).Position, world.Entities.GetTransform(prey).Position)
            .Should().BeLessThan(2 * Tile);
    }

    // Banks of bankHeight on both sides of shallow water (columns 5 to 8), walled in, with a bridge along one row.
    private static (WorldSimulation World, Entity Mob, Entity Prey) Scene(byte bankHeight, int preyColumn, int startRow, bool chasing)
    {
        ChunkWorld2D ground = new(new ProceduralWorldGenerator(42UL), tileSize: Tile);
        _ = ground.Chunks.GetOrCreate(0, 0).Props.RemoveAll(static _ => true);
        for (int y = 0; y <= 16; y++)
        {
            for (int x = 0; x <= 16; x++)
            {
                bool border = x is 0 or 16 || y is 0 or 16;
                bool water = x is >= 5 and <= 8;
                ground.LayTile(x, y, new MapTile(
                    water ? BiomeKind.ShallowWater : BiomeKind.LushPlains, 0.4f, 0.5f, 0.5f, border, 0, water ? (byte)0 : bankHeight));
            }
        }

        for (int x = 5; x <= 8; x++)
        {
            ground.Buildings.ForcePlaceStructure(x, Row, StructureKind.WoodBridge);
        }

        // Posts at the far bridge head: the way off the deck leads straight on, not past its corner over the water.
        ground.Buildings.ForcePlaceStructure(9, Row - 1, StructureKind.StoneWall);
        ground.Buildings.ForcePlaceStructure(9, Row + 1, StructureKind.StoneWall);

        WorldSimulation world = new(tickRate: 30) { WorldPhysics = ground.Physics };
        world.RegisterSystem(new AiBehaviorSystem(new TestAiBody(), ground.NavGrid, Tile));
        Entity prey = world.SpawnEntity(Centre(preyColumn, startRow), radius: 5f);
        world.Entities.SetHealth(prey, new HealthComponent(100f, 100f));
        Entity mob = world.SpawnEntity(Centre(3, startRow), radius: 8f);
        world.Entities.SetHealth(mob, new HealthComponent(50f, 50f));
        world.Entities.SetVelocity(mob, new Velocity2D(Vector2.Zero));
        world.Entities.SetComponent(mob, new AiBrainComponent(
            chasing ? AiState.Chase : AiState.Idle, Centre(3, startRow), AggroRadius: 6 * Tile, AttackRange: 18f, LeashRadius: 4000f, MoveSpeed: 100f,
            TargetEntity: chasing ? prey : default));
        return (world, mob, prey);
    }

    private static Vector2 Centre(int column, int row) => new((column + 0.5f) * Tile, (row + 0.5f) * Tile);

    private static void Step(WorldSimulation world, int ticks)
    {
        for (int i = 1; i <= ticks; i++)
        {
            world.Tick(new FixedTickArgs((ulong)i, 1f / 30f, i / 30f));
        }
    }
}
