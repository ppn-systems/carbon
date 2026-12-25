// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Combat.Cooldowns;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>What a fighting monster does with one tick in the corners a long fight rarely reaches.</summary>
public sealed class MonsterFightChoiceTests
{
    [Fact]
    public void Update_ShooterInAPocketWithTheTargetClose_ShootsWhereItStands()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Pocket(arena, 10, 10);
        Entity archer = arena.SpawnMonster("skeleton_archer", position);
        arena.Engage(archer, arena.SpawnPlayer(position + new Vector2(60f, 0f)));

        arena.Decide();

        Velocity(arena, archer).Should().Be(Vector2.Zero);
        arena.World.Entities.GetComponent<AttackStateComponent>(archer).IsBusy.Should().BeTrue();
    }

    [Fact]
    public void Update_ShooterInTheOpenWithTheTargetClose_BacksOffWithoutShooting()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Entity archer = arena.SpawnMonster("skeleton_archer", position);
        arena.Engage(archer, arena.SpawnPlayer(position + new Vector2(60f, 0f)));

        arena.Decide();

        Velocity(arena, archer).Should().Be(new Vector2(-Speed(arena, archer) * 0.8f, 0f));
        arena.World.Entities.GetComponent<AttackStateComponent>(archer).IsBusy.Should().BeFalse();
    }

    [Fact]
    public void Update_OnlyAttackReadyIsTooFarInside_BacksOff()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Entity lurker = arena.SpawnMonster("bog_lurker", position);
        arena.Engage(lurker, arena.SpawnPlayer(position + new Vector2(40f, 0f)));
        CoolDown(arena, lurker, attack: 2);

        arena.Decide();

        Velocity(arena, lurker).Should().Be(new Vector2(-Speed(arena, lurker) * 0.8f, 0f));
    }

    [Fact]
    public void Update_OneAttackTooCloseAndAnotherOutOfReach_ClosesIn()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Entity lurker = arena.SpawnMonster("bog_lurker", position);
        arena.Engage(lurker, arena.SpawnPlayer(position + new Vector2(40f, 0f)));

        arena.Decide();

        Vector2 velocity = Velocity(arena, lurker);
        velocity.X.Should().BeGreaterThan(0f);
        velocity.Length().Should().BeApproximately(Speed(arena, lurker), 0.001f);
    }

    [Fact]
    public void Update_CrowdedWithNoFreePlace_PushesStraightAtTheTarget()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Enclose(arena, 10, 10);
        Entity wolf = arena.SpawnMonster("frost_wolf", position);
        Entity ally = arena.SpawnMonster("frost_wolf", position + new Vector2(12f, 0f));
        Entity player = arena.SpawnPlayer(position + new Vector2(45f, 0f));
        arena.Engage(wolf, player);
        arena.Engage(ally, player);
        CoolDown(arena, wolf, attack: 1);

        arena.Decide();

        Velocity(arena, wolf).Should().Be(new Vector2(Speed(arena, wolf), 0f));
    }

    [Fact]
    public void Update_ShooterBeyondItsBandWithNothingReady_WalksCloserSlowly()
    {
        FightArena arena = new();
        Vector2 position = FightArena.At(10, 10);
        Entity archer = arena.SpawnMonster("skeleton_archer", position);
        ushort index = arena.Catalog.GetIndex("skeleton_archer");
        float beyond = arena.Catalog.GetPreferredRange(index) + arena.Catalog.GetDefinition(index).Behavior.RangeTolerance + 5f;
        arena.Engage(archer, arena.SpawnPlayer(position + new Vector2(beyond, 0f)));
        CoolDown(arena, archer, attack: 0);
        CoolDown(arena, archer, attack: 1);
        CoolDown(arena, archer, attack: 2);

        arena.Decide();

        Velocity(arena, archer).Should().Be(new Vector2(Speed(arena, archer) * 0.6f, 0f));
    }

    // Walls on three sides: the only way out leads at the target in front.
    private static void Pocket(FightArena arena, int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            arena.Ground.Wall(x - 1, y + dy);
        }

        arena.Ground.Wall(x, y - 1);
        arena.Ground.Wall(x, y + 1);
    }

    private static void Enclose(FightArena arena, int x, int y)
    {
        Pocket(arena, x, y);
        for (int dy = -1; dy <= 1; dy++)
        {
            arena.Ground.Wall(x + 1, y + dy);
        }
    }

    private static void CoolDown(FightArena arena, Entity monster, int attack)
    {
        ushort index = arena.World.Entities.GetComponent<Components.MonsterComponent>(monster).MonsterIndex;
        arena.Catalog.GetAttackProfileRange(index, out ushort first, out _);
        arena.World.Entities.GetAttachmentStore<CooldownTracker>()
            .GetOrAdd(monster, static () => new CooldownTracker())
            .StartCooldown((ushort)(first + attack), arena.Tick, 1000);
    }

    private static Vector2 Velocity(FightArena arena, Entity monster) => arena.World.Entities.GetVelocity(monster).Linear;

    private static float Speed(FightArena arena, Entity monster) => arena.World.Entities.GetComponent<AiBrainComponent>(monster).MoveSpeed;
}
