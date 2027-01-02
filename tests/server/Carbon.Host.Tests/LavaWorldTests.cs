// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Lava burns who stands in it, by the clock, and loses nothing that falls into it (ADR-227 D8).</summary>
public sealed class LavaWorldTests
{
    private const ulong Seed = 1337UL;
    private const ulong Conn = 1UL;
    private const int TickRate = TestWorld.TickRate;
    private const float Tile = 32f;

    private static readonly ChunkWorld2D s_ground = new(new UnderworldWorldGenerator(Seed), tileSize: Tile);
    private static readonly (int X, int Y) s_shore = FindShore(s_ground);

    [Fact]
    public void StepFixedTick_StandingStillInLava_LosesSixPercentOfFullHealthASecond()
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);
        WalkIntoLava(world, hero);
        float max = Health(world, hero).Max;
        int first = LavaHits(sink).Count;

        // Three whole seconds after the first share, whichever tick of the walk it fell on.
        Step(world, TickRate * 3);

        List<float> shares = LavaHits(sink);
        shares.Should().HaveCount(first + 3);
        shares.Should().OnlyContain(damage => damage == max * 0.06f);
        world.StatusEffects.TryGetByKey("burning", out Carbon.Combat.Statuses.Config.StatusEffectDefinition burning).Should().BeTrue();
        sink.StatusSyncs.Last().Entries.Should().ContainSingle(e => e.EffectId == burning.Id, "one is set on fire")
            .Which.Stacks.Should().Be(1, "standing in it lights no second flame");
    }

    [Fact]
    public void StepFixedTick_BesideTheLava_TakesNothing()
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);

        Step(world, TickRate * 5);

        Health(world, hero).Current.Should().Be(Health(world, hero).Max);
        sink.CombatHits.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Seed)]
    [InlineData(4242UL)]
    [InlineData(7UL)]
    public void StepFixedTick_InCreativeMode_APlayerWalksThroughALakeAndIntoAPool_AndNothingStopsThem(ulong seed)
    {
        ChunkWorld2D ground = seed == Seed ? s_ground : new(new UnderworldWorldGenerator(seed), tileSize: Tile);
        foreach ((BiomeKind land, (int X, int Y) shore, int lake) in Lakes(ground))
        {
            (AuthoritativeWorld world, _) = CreateWorld(new TestSinks(), seed);
            _ = world.TryEnterWorld(Conn, Character(TileSpace.Middle(shore.X - 1, shore.Y, Tile)));
            world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
            hero!.IsGodMode = true;
            float goal = (shore.X + lake + 0.5f) * Tile;

            for (uint i = 0; i < TickRate * 20 && Position(world, hero).X < goal; i++)
            {
                world.EnqueueMoveInput(Conn, i + 1U, new Vector2(1f, 0f), sprint: false);
                world.StepFixedTick();
            }

            Position(world, hero).X.Should().BeGreaterThanOrEqualTo(goal, $"nothing stops one in the lava of {land}");
        }
    }

    [Fact]
    public void GetMoveSpeedMultiplier_InLava_IsSlowerTheDeeperOneStands_ButNotForACreatureOfTheFire()
    {
        Vector2 atShore = TileSpace.Middle(s_shore.X, s_shore.Y, Tile) - new Vector2((Tile * 0.5f) - 1f, 0f);
        Vector2 furtherIn = TileSpace.Middle(s_shore.X + 2, s_shore.Y, Tile);
        uint firewalker = uint.MaxValue & ~TerrainMask.Lava;

        float edge = s_ground.Physics.GetMoveSpeedMultiplier(atShore);
        float deep = s_ground.Physics.GetMoveSpeedMultiplier(furtherIn);

        edge.Should().BeLessThan(1f);
        deep.Should().BeLessThan(edge);
        s_ground.Physics.GetMoveSpeedMultiplier(furtherIn, firewalker).Should().Be(1f);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void StepFixedTick_WhomNothingHarms_TakesNothingInLava(bool protectedNow, bool god)
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);
        hero.ProtectedUntilTick = protectedNow ? ulong.MaxValue : 0UL;
        hero.IsGodMode = god;

        WalkIntoLava(world, hero, until: () => LavaShore.IsInLava(s_ground, Position(world, hero)));
        Step(world, TickRate * 3);

        Health(world, hero).Current.Should().Be(Health(world, hero).Max);
        sink.CombatHits.Should().BeEmpty();
    }

    [Fact]
    public void StepFixedTick_DyingInLava_IsADeathByLavaAndTheReviveStandsAshore()
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);
        world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(1f, Health(world, hero).Max));

        WalkIntoLava(world, hero, until: () => hero.IsDead);

        sink.Deaths.Should().ContainSingle().Which.Death.Cause.Should().Be(DeathCause.Lava);
        LavaShore.IsInLava(s_ground, Position(world, hero)).Should().BeTrue("the body lies where it fell");
        int hits = sink.CombatHits.Count;

        world.TryRespawn(Conn).Should().Be(OpStatus.Ok);
        Step(world, TickRate * 2);

        LavaShore.IsInLava(s_ground, Position(world, hero)).Should().BeFalse();
        sink.CombatHits.Should().HaveCount(hits, "nothing burns who stands at the edge");
    }

    [Fact]
    public void StepFixedTick_BurningToDeathAfterLeavingTheLava_IsADeathByLava()
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);
        WalkIntoLava(world, hero);
        world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(0.5f, Health(world, hero).Max));

        for (uint i = 0; i < TickRate * 4 && !hero.IsDead; i++)
        {
            world.EnqueueMoveInput(Conn, 1000U + i, new Vector2(-1f, 0f), sprint: false);
            world.StepFixedTick();
            if (!LavaShore.IsInLava(s_ground, Position(world, hero)))
            {
                break;
            }
        }

        LavaShore.IsInLava(s_ground, Position(world, hero)).Should().BeFalse();
        Step(world, TickRate * 3);

        sink.Deaths.Should().ContainSingle().Which.Death.Cause.Should().Be(DeathCause.Lava);
    }

    // A jump clears it, and the burn that was due waits: it falls on landing, so hopping saves nothing.
    [Fact]
    public void StepFixedTick_HoppingAcrossLava_BurnsOnLandingWhenASecondHasPassed()
    {
        (AuthoritativeWorld world, StatusRecordingSink sink) = CreateWorld();
        PlayerState hero = Enter(world);
        WalkIntoLava(world, hero);
        bool Airborne() => world.Simulation.Entities.TryGetComponent(hero.Entity, out JumpComponent jump) && jump.IsAirborne;
        int hits = LavaHits(sink).Count;
        uint sequence = 2000U;

        // Hop after hop through more than a second: only a landing can burn.
        for (int i = 0; i < TickRate * 3 && LavaHits(sink).Count == hits; i++)
        {
            world.EnqueueMoveInput(Conn, sequence++, Vector2.Zero, sprint: false, jump: !Airborne());
            world.StepFixedTick();
            if (Airborne())
            {
                LavaHits(sink).Should().HaveCount(hits, "nothing burns who is in the air");
            }
        }

        LavaHits(sink).Should().HaveCount(hits + 1);
    }

    [Fact]
    public void TryEnterWorld_AfterLeavingInLava_ComesBackAtItsEdge()
    {
        (AuthoritativeWorld world, _) = CreateWorld();
        Vector2 inLava = TileSpace.Middle(s_shore.X, s_shore.Y, Tile);

        _ = world.TryEnterWorld(Conn, Character(inLava));
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();

        Position(world, hero!).Should().Be(LavaShore.Ashore(s_ground, inLava));
        LavaShore.IsInLava(s_ground, Position(world, hero!)).Should().BeFalse();
    }

    [Fact]
    public void Spawn_ADropIntoLava_LiesAtTheEdge()
    {
        WorldSimulation simulation = new(TickRate);
        GroundLootRig rig = new(
            simulation, TestTables.Of(ItemRules.LoadShippedDefaults(), null), new NetworkIds(5000UL), TestClock.At(100UL), s_ground);
        Vector2 inLava = TileSpace.Middle(s_shore.X, s_shore.Y, Tile);

        rig.Drops.Spawn(inLava, new ItemSlot(4U, 1));

        simulation.TryGetEntityByNetworkId(5001UL, out Entity drop).Should().BeTrue();
        Vector2 lies = simulation.Entities.GetTransform(drop).Position;
        lies.Should().Be(LavaShore.Ashore(s_ground, inLava));
        LavaShore.IsInLava(s_ground, lies).Should().BeFalse();
    }

    [Fact]
    public void TryPlaceStructure_OnLava_IsRefused()
    {
        (AuthoritativeWorld world, _) = CreateWorld();
        _ = Enter(world);

        world.TryPlaceStructure(Conn, s_shore.X, s_shore.Y, StructureKind.Campfire).Status.Should().NotBe(OpStatus.Ok);
    }

    [Fact]
    public void StepFixedTick_APlayerBurningInLava_AllocatesNothing()
    {
        (AuthoritativeWorld world, _) = CreateWorld(new TestSinks());
        PlayerState hero = Enter(world);
        WalkIntoLava(world, hero, until: () => LavaShore.IsInLava(s_ground, Position(world, hero)));
        float max = Health(world, hero).Max;
        void Burn(int tick)
        {
            // Kept alive through more seconds than it has shares of health.
            world.Simulation.Entities.SetHealth(hero.Entity, new HealthComponent(max, max));
            world.StepFixedTick();
        }

        AllocationResult window = AllocationProbe.Measure(TickRate * 5, warmupIterations: TickRate * 10, Burn);

        Health(world, hero).Current.Should().BeLessThan(max);
        window.Bytes.Should().Be(0);
    }

    private static void WalkIntoLava(AuthoritativeWorld world, PlayerState hero, Func<bool>? until = null)
    {
        float max = Health(world, hero).Current;
        until ??= () => Health(world, hero).Current < max;
        for (uint i = 0; i < TickRate * 3; i++)
        {
            // East, until the body is well inside the first tile of lava.
            bool deep = Position(world, hero).X >= (s_shore.X + 0.5f) * Tile;
            world.EnqueueMoveInput(Conn, i + 1U, deep ? Vector2.Zero : new Vector2(1f, 0f), sprint: false);
            world.StepFixedTick();
            if (until())
            {
                // Stop where it is, so that it stands.
                world.EnqueueMoveInput(Conn, i + 2U, Vector2.Zero, sprint: false);
                return;
            }
        }

        throw new InvalidOperationException("The hero did not reach the lava.");
    }

    private static List<float> LavaHits(StatusRecordingSink sink) =>
        [.. sink.CombatHits.Where(h => h.StatusEffectId == 0).Select(h => h.Damage)];

    private static HealthComponent Health(AuthoritativeWorld world, PlayerState hero) =>
        world.Simulation.Entities.GetHealth(hero.Entity);

    private static Vector2 Position(AuthoritativeWorld world, PlayerState hero) =>
        world.Simulation.Entities.GetTransform(hero.Entity).Position;

    private static PlayerState Enter(AuthoritativeWorld world)
    {
        _ = world.TryEnterWorld(Conn, Character(TileSpace.Middle(s_shore.X - 1, s_shore.Y, Tile)));
        world.Players.TryGetByConnection(Conn, out PlayerState? hero).Should().BeTrue();
        hero!.ProtectedUntilTick = 0UL;
        return hero;
    }

    private static CharacterRecord Character(Vector2 position) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Delver", 1, default, position.X, position.Y, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

    private static void Step(AuthoritativeWorld world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.StepFixedTick();
        }
    }

    private static (AuthoritativeWorld World, StatusRecordingSink Sink) CreateWorld()
    {
        StatusRecordingSink sink = new();
        return (CreateWorld(sink).World, sink);
    }

    private static (AuthoritativeWorld World, WorldSinks Sinks) CreateWorld(TestSinks sink, ulong seed = Seed)
    {
        AuthoritativeWorld world = TestWorld.Create(sink, d => d with
        {
            WorldId = "underworld",
            WorldKind = WorldKind.Dungeon,
            GeneratorKind = "underworld",
            WorldSeed = seed,
            TileSize = Tile,
            Frequency = ProceduralWorldGenerator.DefaultFrequency,
            Entropy = TestGameplayEntropy.Create(7UL),
        });
        return (world, sink);
    }

    // In each land of the underworld, the widest run of lava with level, dry, walkable ground at both ends of it, west and east.
    private static IEnumerable<(BiomeKind Land, (int X, int Y) Shore, int Width)> Lakes(ChunkWorld2D world)
    {
        Dictionary<BiomeKind, ((int X, int Y) Shore, int Width)> found = [];
        for (int y = -600; y < 600; y += 2)
        {
            for (int x = -600; x < 600; x++)
            {
                MapTile floor = world.Ground.PeekTile(x - 1, y);
                if (!floor.IsDryGround || floor.HeightLevel != 0 || !world.NavGrid.IsWalkable(x - 1, y))
                {
                    continue;
                }

                int width = 0;
                while (width < 40 && IsLavaTile(world, x + width, y))
                {
                    width++;
                }

                BiomeKind land = world.Ground.PeekTile(x, y).Biome;
                MapTile far = world.Ground.PeekTile(x + width, y);
                if (width >= 3 && far.IsDryGround && far.HeightLevel == 0 && world.NavGrid.IsWalkable(x + width, y) && (!found.TryGetValue(land, out ((int X, int Y) Shore, int Width) best) || width > best.Width))
                {
                    found[land] = ((x, y), width);
                }
            }
        }

        found.Should().HaveCount(4, "each land of the underworld has lava");
        return found.Select(f => (f.Key, f.Value.Shore, f.Value.Width));
    }

    private static bool IsLavaTile(ChunkWorld2D world, int x, int y)
    {
        MapTile tile = world.Ground.PeekTile(x, y);
        return tile.IsLava;
    }

    // The west end of a stretch of lava with dry, level, empty floor before it.
    private static (int X, int Y) FindShore(ChunkWorld2D world)
    {
        for (int y = -600; y < 600; y += 3)
        {
            for (int x = -600; x < 600; x++)
            {
                bool fits = true;
                for (int dy = -1; dy <= 1 && fits; dy++)
                {
                    for (int dx = -3; dx <= 4 && fits; dx++)
                    {
                        MapTile tile = world.Ground.PeekTile(x + dx, y + dy);
                        fits = dx < 0 ? tile.IsDryGround && tile.HeightLevel == 0 : tile.IsLava;
                    }
                }

                if (fits && world.NavGrid.IsWalkable(x - 1, y))
                {
                    return (x, y);
                }
            }
        }

        throw new InvalidOperationException("No shore of lava near the origin.");
    }
}
