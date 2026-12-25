// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.AI.Components;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;
using Conn = Carbon.Host.Tests.DefenceWorldFixture;

namespace Carbon.Host.Tests;

/// <summary>ADR-112 in a real world: which actors may think less often, and who counts as near.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class MonsterThinkingRateWorldTests
{
    // The view radius is 24 tiles and ADR-112 D1 adds 8.
    private const float WatchRadius = 32f * 32f;

    private static readonly CreatureContent s_creatures =
        CreatureContent.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Theory]
    [InlineData(MonsterRank.Normal, true)]
    [InlineData(MonsterRank.Elite, true)]
    [InlineData(MonsterRank.Boss, false)]
    public async Task Spawn_InTheOpenWorld_OnlyABossStaysOnEveryTick(MonsterRank rank, bool slows)
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.EnterAsync(Conn.Conn, horns: 0).ConfigureAwait(true);

        Entity monster = Spawn(f, new Vector2(64f, 0f), rank);

        Brain(f, monster).SlowsWhenUnwatched.Should().Be(slows);
    }

    [Fact]
    public void Populate_VillageGuardsAndOtherActors_StayOnEveryTick()
    {
        using TowerWorldFixture f = new();
        _ = f.Join();
        f.Town.StepFixedTick();
        WorldSimulation simulation = f.Town.Simulation;

        List<bool> slows = [];
        ReadOnlySpan<int> slots = simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        for (int i = 0; i < slots.Length; i++)
        {
            Entity actor = simulation.Entities.GetEntity(slots[i]);
            if (!simulation.Entities.HasComponent<MonsterComponent>(actor))
            {
                slows.Add(simulation.Entities.GetComponent<AiBrainComponent>(actor).SlowsWhenUnwatched);
            }
        }

        slows.Should().NotBeEmpty("the town has guards and merchants").And.AllBeEquivalentTo(false);
    }

    [Fact]
    public async Task Spawn_InADefenceBattle_StaysOnEveryTick()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.EnterWithPostAsync().ConfigureAwait(true);
        f.Blow();
        f.Step(2);

        f.Battle.Monsters.Select(m => Brain(f, m).SlowsWhenUnwatched).Should().NotBeEmpty().And.AllBeEquivalentTo(false);
    }

    [Fact]
    public async Task Spawn_InTheTower_StaysOnEveryTick()
    {
        using TowerWorldFixture f = new();
        TowerWorldFixture.Climber hero = f.Join();
        await f.EnterAsync(hero).ConfigureAwait(true);
        f.Step(1);

        f.Monsters().Select(m => f.Tower.Simulation.Entities.GetComponent<AiBrainComponent>(m.Entity).SlowsWhenUnwatched)
            .Should().NotBeEmpty().And.AllBeEquivalentTo(false);
    }

    [Fact]
    public async Task Spawn_InARift_StaysOnEveryTick()
    {
        using RiftWorldFixture f = new();
        await f.StartAsync(f.Party("An", "Binh")).ConfigureAwait(true);

        f.Monsters().Select(m => f.Rift.Simulation.Entities.GetComponent<AiBrainComponent>(m.Entity).SlowsWhenUnwatched)
            .Should().NotBeEmpty().And.AllBeEquivalentTo(false);
    }

    [Fact]
    public void Raise_TheWorldBoss_StaysOnEveryTick()
    {
        WorldBossFixture f = new();
        f.Raise();

        f.World.Simulation.Entities.GetComponent<AiBrainComponent>(f.World.WorldBoss.WorldBossEntity).SlowsWhenUnwatched.Should().BeFalse();
    }

    [Fact]
    public async Task StepFixedTick_AMonsterFarFromEveryLivingPlayer_ThinksEveryFourthTickUntilOneComesNear()
    {
        using DefenceWorldFixture f = await DefenceWorldFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.EnterAsync(Conn.Conn, horns: 0).ConfigureAwait(true);
        _ = await f.EnterAsync(Conn.Conn + 1, horns: 0).ConfigureAwait(true);
        Entity monster = Spawn(f, new Vector2(64f, 0f), MonsterRank.Normal);
        WorldSimulation simulation = f.World.Simulation;
        f.World.Players.TryGetByConnection(Conn.Conn, out PlayerState? first).Should().BeTrue();
        f.World.Players.TryGetByConnection(Conn.Conn + 1, out PlayerState? second).Should().BeTrue();
        Vector2 home = simulation.Entities.GetTransform(monster).Position;

        // It waits at home, counting down, with nothing to notice.
        simulation.Entities.SetComponent(monster, Brain(f, monster) with { State = AiState.Patrol, TargetEntity = default, AggroRadius = 0f, PatrolRadius = 96f, PatrolWaitTicks = 1000 });

        uint[] Countdown(int ticks)
        {
            uint[] counted = new uint[ticks];
            for (int i = 0; i < ticks; i++)
            {
                uint before = Brain(f, monster).PatrolWaitTicks;
                f.Step(1);
                counted[i] = before - Brain(f, monster).PatrolWaitTicks;
            }

            return counted;
        }

        void Stand(Entity player, float distance) =>
            simulation.Entities.GetTransform(player).Position = home + new Vector2(-distance, 0f);

        Stand(first!.Entity, WatchRadius - 16f);
        Stand(second!.Entity, 4000f);
        Countdown(4).Should().Equal(1U, 1U, 1U, 1U);

        Stand(first.Entity, WatchRadius + 16f);
        Countdown(8).Order().Should().Equal(0U, 0U, 0U, 0U, 0U, 0U, 4U, 4U);

        // A dead player sees nothing that needs a quick brain.
        Stand(first.Entity, 100f);
        first.IsDead = true;
        Countdown(8).Order().Should().Equal(0U, 0U, 0U, 0U, 0U, 0U, 4U, 4U);

        first.IsDead = false;
        Countdown(4).Should().Equal(1U, 1U, 1U, 1U);
    }

    private static AiBrainComponent Brain(DefenceWorldFixture f, Entity monster) =>
        f.World.Simulation.Entities.GetComponent<AiBrainComponent>(monster);

    // One tick binds it, which is when the world decides its rate.
    private static Entity Spawn(DefenceWorldFixture f, Vector2 fromSpawn, MonsterRank rank)
    {
        MonsterDefinition definition = s_creatures.Catalog.GetDefinition(0);
        ScaledMonsterStats stats = new MonsterScaling(s_creatures.Spawning).Compute(0f, false, definition);
        Entity monster = MonsterFactory.Spawn(f.World.Simulation, s_creatures.Catalog,
            new MonsterBirth(
                0, f.World.DefaultSpawnWorldPosition + fromSpawn, stats, s_creatures.Spawning.MonsterLayer,
                s_creatures.Spawning.TargetLayerMask)
            { Rank = rank });
        f.Step(1);
        return monster;
    }
}
