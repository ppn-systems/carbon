// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Combat.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>ADR-227 D10: one that lies hidden does nothing until someone comes near or strikes it, then shows itself first.</summary>
public sealed class HiddenMonsterTests
{
    private const string Snapper = "gloom_snapper";

    [Fact]
    public void Step_NobodyNear_LiesHiddenWhereItWasBorn()
    {
        FightArena arena = new();
        _ = arena.SpawnPlayer(FightArena.At(30, 10));
        Vector2 at = FightArena.At(10, 10);
        Entity monster = arena.SpawnMonster(Snapper, at);

        for (int tick = 0; tick < 90; tick++)
        {
            arena.Step();
        }

        Brain(arena, monster).IsLyingHidden().Should().BeTrue();
        arena.Position(monster).Should().Be(at);
    }

    [Fact]
    public void Step_PreyWithinReach_ShowsItselfForItsTicksAndThenGoesAfterIt()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(11, 10));
        Vector2 at = FightArena.At(10, 10);
        Entity monster = arena.SpawnMonster(Snapper, at);
        uint emergeTicks = arena.Catalog.GetDefinition(arena.Catalog.GetIndex(Snapper)).Behavior.EmergeTicks;

        arena.Step();
        Brain(arena, monster).IsLyingHidden().Should().BeFalse("it is told to show itself on the tick it notices");

        for (uint tick = 1; tick < emergeTicks; tick++)
        {
            arena.Step();
            arena.State(monster).Should().Be(AiState.Hidden, "tick {0}", tick);
            arena.Position(monster).Should().Be(at);
            arena.World.Entities.GetComponent<AttackStateComponent>(monster).IsBusy.Should().BeFalse("tick {0}", tick);
        }

        arena.Step();
        arena.State(monster).Should().NotBe(AiState.Hidden);
        Brain(arena, monster).TargetEntity.Should().Be(player);
    }

    [Fact]
    public void Struck_FromAfar_ShowsItself()
    {
        FightArena arena = new();
        Entity player = arena.SpawnPlayer(FightArena.At(20, 10));
        Entity monster = arena.SpawnMonster(Snapper, FightArena.At(10, 10));
        arena.Step();

        BlowResponse.Struck(arena.World, monster, player, 1f, arena.MonsterLayer, new Entity[8]);
        arena.Step();

        Brain(arena, monster).IsLyingHidden().Should().BeFalse();
        Brain(arena, monster).TargetEntity.Should().Be(player);
    }

    [Fact]
    public void Step_OneWhoLurksInLava_WithPreyOnDryGroundBesideIt_StaysHidden_AndAllocatesNothing()
    {
        FightArena arena = new();
        _ = arena.SpawnPlayer(FightArena.At(11, 10));
        Entity monster = arena.SpawnMonster("magma_tortoise", FightArena.At(10, 10));

        AllocationResult window = AllocationProbe.Measure(300, warmupIterations: 400, _ => arena.Step());

        Brain(arena, monster).TargetEntity.Should().Be(default(Entity), "the ground of the arena is no lava");
        window.Bytes.Should().Be(0);
    }

    private static AiBrainComponent Brain(FightArena arena, Entity monster) =>
        arena.World.Entities.GetComponent<AiBrainComponent>(monster);
}
