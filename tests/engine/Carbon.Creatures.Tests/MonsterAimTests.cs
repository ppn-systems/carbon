// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>How far ahead of a runner a monster shoots is set by its rank, up to the moment its aim locks.</summary>
public sealed class MonsterAimTests
{
    private const float TickSeconds = 1f / 30f;

    [Fact]
    public void Shot_AtTheSameRunner_IsLedByTheShareOfTheShootersRank()
    {
        float common = LeadSecondsAtRelease(MonsterRank.Normal);
        float boss = LeadSecondsAtRelease(MonsterRank.Boss);

        common.Should().BeGreaterThan(0.05f, "a common archer leads a runner too");
        (boss / common).Should().BeApproximately(0.98f / 0.55f, 0.02f);
    }

    // Seconds of the runner's movement the aim, when it locks, is ahead of where the runner was seen.
    private static float LeadSecondsAtRelease(MonsterRank rank)
    {
        Vector2 run = new(0f, 60f);
        SpawningConfig config = CreatureTestData.LoadSpawning();
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        WorldSimulation world = new(tickRate: 30) { WorldPhysics = new TileObstacleGrid(40, 40) };
        CreatureSystems systems = CreatureSystems.Register(
            world,
            catalog,
            config,
            new SpawnGround(new FixedBiomeSampler(BiomeKind.LushPlains), new Vector2(-1_000_000f, 0f)),
            TestGameplayKeys.Entropy(5UL),
            new CreatureHooks(new TestCreatureAttackEffects()));
        Entity runner = world.SpawnEntity(new Vector2(200f, 320f), radius: 6f);
        world.Entities.SetCollider(runner, Collider2D.CreateCircle(6f) with { Layer = config.TargetLayerMask });
        world.Entities.SetHealth(runner, new HealthComponent(1_000_000f, 1_000_000f));
        world.Entities.SetVelocity(runner, new Velocity2D(run));

        ushort index = catalog.GetIndex("skeleton_archer");
        ScaledMonsterStats stats = systems.Spawner.Scaling.Compute(0f, isNight: false, catalog.GetDefinition(index));
        Entity archer = MonsterFactory.Spawn(world, catalog,
            new MonsterBirth(index, new Vector2(360f, 320f), stats, config.MonsterLayer, config.TargetLayerMask) { Rank = rank });
        AiBrainComponent brain = world.Entities.GetComponent<AiBrainComponent>(archer);
        world.Entities.SetComponent(archer, brain with { State = AiState.Chase, TargetEntity = runner });

        float lead = 0f;
        Vector2 aim = default;
        for (ulong tick = 0; tick < 90; tick++)
        {
            Vector2 seen = world.Entities.GetTransform(runner).Position;
            world.Events.ClearAll();
            world.Tick(new FixedTickArgs(tick, TickSeconds, tick * TickSeconds));
            AttackStateComponent attack = world.Entities.GetComponent<AttackStateComponent>(archer);
            if (attack.Phase == AttackPhase.Windup && attack.TargetPosition != aim)
            {
                aim = attack.TargetPosition;
                lead = (attack.TargetPosition.Y - seen.Y) / run.Y;
            }
            else if (attack.Phase == AttackPhase.Active)
            {
                attack.Kind.Should().Be(AttackKind.Projectile);
                return lead;
            }
        }

        throw new Xunit.Sdk.XunitException($"the {rank} archer never shot");
    }
}
