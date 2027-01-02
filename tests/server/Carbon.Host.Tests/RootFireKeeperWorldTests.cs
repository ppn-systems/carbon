// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Landmarks.Places;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>A real underworld: the keeper rises at its lair and the fight with it stays on the tick's budget.</summary>
public sealed class RootFireKeeperWorldTests(ITestOutputHelper output)
{
    private const float Tile = 32f;
    private const ulong Connection = 473UL;

    [Fact]
    public async Task AHeroNearALair_MeetsTheKeeper_AndTheFightKeepsTheTickBudget()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        (AuthoritativeWorld world, Vector2 lair, Entity keeper) = await RaiseTheKeeperAsync(db);
        WorldSimulation simulation = world.Simulation;
        Entity player = Hero(world);

        // The fight: the hero cannot fall, so the keeper goes on striking.
        bool struck = false;
        for (int i = 0; i < 300; i++)
        {
            Endure(simulation, player);
            world.StepFixedTick();
            struck |= simulation.Entities.TryGetComponent(keeper, out AttackStateComponent state) && state.Phase != AttackPhase.None;
        }

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 0, i =>
        {
            Endure(simulation, player);
            world.StepFixedTick();
        });
        output.WriteLine($"fight: {window.BytesPerIteration:F1} B/tick ({window})");

        struck.Should().BeTrue("the keeper has to attack for the fight to be measured");
        window.BytesPerIteration.Should().BeLessThanOrEqualTo(ServerTickAllocationTests.MaxBytesPerTick, window.ToString());
    }

    [Fact]
    public async Task Keeper_LuredToEachSideOfItsYard_GoesHome()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        (AuthoritativeWorld world, Vector2 lair, Entity keeper) = await RaiseTheKeeperAsync(db);
        WorldSimulation simulation = world.Simulation;
        Entity player = Hero(world);
        const float Yard = RootFireKeeper.YardTiles * Tile;
        PlaceSites temples = ((UnderworldWorldGenerator)world.Features.ChunkWorld.Generator).Places.Single(static p => p.Kind == PlaceKind.GreatTemple);
        (int cellX, int cellY) = temples.Grid.CellOfTile((int)MathF.Floor(lair.X / Tile), (int)MathF.Floor(lair.Y / Tile));
        temples.GetCell(cellX, cellY).Exists.Should().BeTrue("the walk home is tried among the walls of the great temple");

        foreach (Vector2 side in new[] { Vector2.UnitX, Vector2.UnitY, -Vector2.UnitX, -Vector2.UnitY })
        {
            // Lured: the hero stays a few steps ahead of it for half a minute, then is far off past the yard.
            float farthest = 0f;
            for (int i = 0; i < 1800; i++)
            {
                Vector2 at = simulation.Entities.GetTransform(keeper).Position;
                float ahead = i < 900 ? MathF.Min(Vector2.Dot(at - lair, side) + (5f * Tile), 30f * Tile) : 30f * Tile;
                Place(simulation, player, lair + (side * ahead));
                Endure(simulation, player);
                world.StepFixedTick();
                farthest = MathF.Max(farthest, Vector2.Distance(simulation.Entities.GetTransform(keeper).Position, lair));
            }

            farthest.Should().BeGreaterThan(3f * Tile, "it has to be lured out for the walk home to mean anything, to the {0}", side);
            farthest.Should().BeLessThanOrEqualTo(Yard + Tile, "the keeper follows nobody out of its yard, to the {0}", side);
            Vector2.Distance(simulation.Entities.GetTransform(keeper).Position, lair)
                .Should().BeLessThanOrEqualTo(3f * Tile, "it goes home again from the side {0}", side);
        }
    }

    private static void Place(WorldSimulation simulation, Entity entity, Vector2 at) =>
        simulation.Entities.SetTransform(entity, new Transform2D(at));

    // A real underworld with a hero beside a lair, stepped until the keeper has risen there.
    private static async Task<(AuthoritativeWorld World, Vector2 Lair, Entity Keeper)> RaiseTheKeeperAsync(CarbonDatabase db)
    {
        WorldDirectory directory = TestWorld.CreateDirectoryOfOne(new TestSinks().ToWorldSinks(), d => d with
        {
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = WorldGeneratorKinds.Underworld,
            ChunkDeltaStore = db.ChunkDeltas,
            CharacterStore = db.Characters,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(473UL),
        });
        AuthoritativeWorld world = directory.DefaultWorld;
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        (int tileX, int tileY) = FindLair((UnderworldWorldGenerator)world.Features.ChunkWorld.Generator);

        Vector2 lair = new((tileX + 0.5f) * Tile, (tileY + 0.5f) * Tile);
        DateTimeOffset createdAt = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        Guid account = Guid.NewGuid();
        CharacterRecord hero = new(Guid.NewGuid(), account, "Delver", 1, default, lair.X + (2f * Tile), lair.Y, 100f, 100f, 0, [], createdAt);
        _ = await db.Accounts.TryCreateAsync(new AccountRecord(account, "delver", "DELVER", new PasswordVerifier(string.Empty), createdAt, false)).ConfigureAwait(true);
        _ = await db.Characters.TryCreateAsync(hero).ConfigureAwait(true);
        directory.TryEnterWorld(Connection, hero).Status.Should().Be(OpStatus.Ok);

        WorldSimulation simulation = world.Simulation;
        Entity keeper = Entity.Null;
        for (int i = 0; i < 2000 && keeper == Entity.Null; i++)
        {
            world.StepFixedTick();
            keeper = Keeper(world);
            await Task.Delay(2).ConfigureAwait(true);
        }

        keeper.Should().NotBe(Entity.Null, "the keeper rises at its lair once the workers have found it");
        return (world, lair, keeper);
    }

    private static (int X, int Y) FindLair(UnderworldWorldGenerator generator)
    {
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                if (generator.Lairs.TryGet(x, y, out (int TileX, int TileY) tile))
                {
                    return tile;
                }
            }
        }

        throw new InvalidOperationException("No lair near the start of the underworld.");
    }

    private static void Endure(WorldSimulation simulation, Entity player) =>
        simulation.Entities.SetHealth(player, new HealthComponent(1_000_000f, 1_000_000f));

    private static Entity Hero(AuthoritativeWorld world)
    {
        WorldProbe.Players(world).TryGetByConnection(Connection, out PlayerState? state).Should().BeTrue();
        return state!.Entity;
    }

    private static Entity Keeper(AuthoritativeWorld world)
    {
        WorldSimulation simulation = world.Simulation;
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        foreach (int slot in simulation.Entities.GetPool<MonsterComponent>().EntitySlots)
        {
            Entity entity = simulation.Entities.GetEntity(slot);
            if (catalog.GetDefinition(simulation.Entities.GetComponent<MonsterComponent>(entity).MonsterIndex).ArchetypeId == RootFireKeeper.ArchetypeId)
            {
                return entity;
            }
        }

        return Entity.Null;
    }
}
