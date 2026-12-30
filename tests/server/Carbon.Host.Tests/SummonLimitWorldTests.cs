// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Generators;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>How many a cry for help calls, and what the called are in an arena.</summary>
public sealed class SummonLimitWorldTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(5, 1)]
    [InlineData(6, 0)]
    [InlineData(9, 0)]
    public void Summon_WithMonstersAlreadyStanding_CallsNoMoreThanTheMostThatStand(int standing, int called)
    {
        AuthoritativeWorld world = Create(WorldKind.Overworld, "procedural");
        Entity caller = Spawn(world, "wild_slime", 10);
        for (int i = 1; i < standing; i++)
        {
            _ = Spawn(world, "wild_slime", 10);
        }

        world.StepFixedTick(); // the tick gives them identities and puts them where the summoner counts them
        int before = WorldProbe.Actors(world).Count;

        Call(world, caller, 2);

        (WorldProbe.Actors(world).Count - before).Should().Be(called);
    }

    [Fact]
    public void Summon_InAnArena_CallsMonstersOfTheCallersLevel()
    {
        AuthoritativeWorld world = Create(WorldKind.Dungeon, WorldGeneratorFactory.TowerKind);
        Entity caller = Spawn(world, "wild_slime", 33);
        WorldProbe.BindSpawned(world);
        ulong[] before = [.. WorldProbe.Actors(world).Keys];

        Call(world, caller, 2);

        NpcActorProfile[] minions = [.. WorldProbe.Actors(world).Where(a => !before.Contains(a.Key)).Select(a => a.Value)];
        minions.Should().HaveCount(2);
        minions.Should().OnlyContain(m => m.Level == 33);
    }

    private static AuthoritativeWorld Create(WorldKind kind, string generator) => TestWorld.Create(new TestSinks(), d => d with
    {
        WorldKind = kind,
        GeneratorKind = generator,
        Creatures = TestCreatures.WithoutWanderers(),
        Entropy = TestGameplayEntropy.Create(4UL),
    });

    private static Entity Spawn(AuthoritativeWorld world, string monsterId, int level)
    {
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        CreatureSystems creatures = WorldProbe.CreatureSystemsOf(world);
        catalog.TryGetIndex(monsterId, out ushort index).Should().BeTrue();
        MonsterDefinition def = catalog.GetDefinition(index);
        ScaledMonsterStats stats = creatures.Spawner.Scaling.Compute(0f, false, def) with { Level = level };
        MonsterBirth birth = new(index, world.DefaultSpawnWorldPosition, stats, WorldLayers.Monster, WorldLayers.Player) { Rank = MonsterRank.Normal };
        return MonsterFactory.Spawn(world.Simulation, catalog, in birth);
    }

    // What a summoning attack publishes on its first active tick, then the step that answers it and the births.
    private static void Call(AuthoritativeWorld world, Entity caller, int count)
    {
        MonsterCatalog catalog = WorldProbe.Creatures(world);
        ushort profile = 0;
        while (!(catalog.TryGetAttackProfileDefinition(profile, out AttackProfileDefinition? found) && found!.SummonMonsterId == "wild_slime"))
        {
            profile++;
        }

        lock (WorldProbe.Gate(world))
        {
            world.Simulation.Events.Clear<AttackUtilityEvent>();
            world.Simulation.Events.Publish(new AttackUtilityEvent(caller, profile, 0f, (byte)count));
            WorldProbe.ProcessAttackUtilities(world);
            WorldProbe.BindSpawned(world);
        }
    }
}
