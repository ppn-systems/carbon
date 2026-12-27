// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>ADR-134: a monster born in sight stands until it has arrived, and is told apart from one that is not.</summary>
public sealed class MonsterArrivalTests
{
    private const int OrdinaryTicks = 18;
    private const int BossTicks = 60;

    [Fact]
    public void Step_SeenBirthBesideItsPrey_MovesNoUnitAndStartsNoAttackBeforeItsTick()
    {
        FightArena arena = new();
        Vector2 at = FightArena.At(10, 10);
        Entity player = arena.SpawnPlayer(FightArena.At(11, 10));
        Entity monster = arena.SpawnArriving("skeleton_archer", at);
        arena.TakeNote(monster, player);

        for (int tick = 1; tick < OrdinaryTicks; tick++)
        {
            arena.Step();
            arena.Position(monster).Should().Be(at, "tick {0}", tick);
            arena.World.Entities.GetComponent<AttackStateComponent>(monster).IsBusy.Should().BeFalse("tick {0}", tick);
            arena.State(monster).Should().Be(AiState.Arriving, "tick {0}", tick);
        }

        arena.Step();
        arena.State(monster).Should().NotBe(AiState.Arriving);
    }

    [Fact]
    public void Step_ArrivalOver_WalksAtItsTarget()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(16, 10));
        Entity monster = arena.SpawnArriving("wild_slime", FightArena.At(10, 10));
        float before = Vector2.Distance(arena.Position(monster), arena.Position(player));

        for (int tick = 0; tick < OrdinaryTicks + 20; tick++)
        {
            arena.Step();
        }

        arena.World.Entities.GetComponent<AiBrainComponent>(monster).TargetEntity.Should().Be(player);
        Vector2.Distance(arena.Position(monster), arena.Position(player)).Should().BeLessThan(before - 16f);
    }

    [Fact]
    public void Struck_WhileArriving_TakesNoteOfTheAttackerAndKeepsItsTick()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(40, 40));
        Entity monster = arena.SpawnArriving("wild_slime", FightArena.At(10, 10));
        Entity[] scratch = new Entity[8];
        arena.Step();

        BlowResponse.Struck(arena.World, monster, player, 1f, arena.MonsterLayer, scratch);

        arena.State(monster).Should().Be(AiState.Arriving, "a blow does not cut the arrival short");
        arena.World.Entities.GetComponent<AiBrainComponent>(monster).TargetEntity.Should().Be(player);
        for (int tick = 1; tick < OrdinaryTicks - 1; tick++)
        {
            arena.Step();
            arena.State(monster).Should().Be(AiState.Arriving);
        }

        arena.Step();
        arena.State(monster).Should().Be(AiState.Chase);
    }

    [Fact]
    public void TargetLost_WhileArriving_ForgetsItAndKeepsItsTick()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(40, 40));
        Entity monster = arena.SpawnArriving("wild_slime", FightArena.At(10, 10));
        arena.TakeNote(monster, player);

        EnemyLoss.Forget(arena.World.Entities, monster, player);

        arena.World.Entities.GetComponent<AiBrainComponent>(monster).TargetEntity.Should().Be(Entity.Null);
        for (int tick = 1; tick < OrdinaryTicks; tick++)
        {
            arena.Step();
            arena.State(monster).Should().Be(AiState.Arriving, "tick {0}", tick);
        }

        arena.Step();
        arena.State(monster).Should().NotBe(AiState.Arriving).And.NotBe(AiState.ReturnHome);
    }

    [Fact]
    public void Join_WhileArriving_FollowsTheCallerOnlyOnceItHasArrived()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(40, 40));
        Entity minion = arena.SpawnArriving("wild_slime", FightArena.At(10, 10));

        FightJoining.Join(arena.World.Entities, minion, player);

        arena.State(minion).Should().Be(AiState.Arriving);
        arena.World.Entities.GetComponent<AiBrainComponent>(minion).TargetEntity.Should().Be(player);
    }

    [Fact]
    public void Spawn_Boss_TakesTwoSeconds()
    {
        FightArena arena = new();
        Entity boss = arena.SpawnArriving("glacial_titan", FightArena.At(10, 10), MonsterRank.Boss);

        arena.World.Entities.GetComponent<AiBrainComponent>(boss).ArrivalTicks.Should().Be(BossTicks);
    }

    [Fact]
    public void Spawn_UnseenBirth_ActsAtOnce()
    {
        FightArena arena = new();
        Entity monster = arena.SpawnMonster("wild_slime", FightArena.At(10, 10));

        arena.State(monster).Should().NotBe(AiState.Arriving);
        arena.World.Entities.GetComponent<AiBrainComponent>(monster).ArrivalTicks.Should().Be(0U);
    }
}
