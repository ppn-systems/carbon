// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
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

/// <summary>A hit pushes a monster back, and an enraged boss chases faster.</summary>
public sealed class MonsterFightTests
{
    private const float TickSeconds = 1f / 30f;
    private const float Push = 135f;

    // A chasing monster advances towards -x, so a push towards +x is told apart from its own movement.
    [Theory]
    [InlineData("wild_slime", MonsterRank.Normal, 1f)]
    [InlineData("wild_slime", MonsterRank.Veteran, 1f)]
    [InlineData("wild_slime", MonsterRank.Elite, 0.5f)]
    [InlineData("wild_slime", MonsterRank.Champion, 0.5f)]
    [InlineData("wild_slime", MonsterRank.Mythic, 0.5f)]
    public void Knockback_ChasingMonster_IsPushedForFiveTicksThenChasesAgain(string id, MonsterRank rank, float scale)
    {
        Arena arena = new();
        Entity monster = arena.SpawnChaser(id, new Vector2(400f, 320f), rank);
        arena.Step(2);
        float start = arena.Position(monster).X;

        arena.Hit(monster, Vector2.UnitX * Push);
        for (int tick = 0; tick < KnockbackComponent.DurationTicks; tick++)
        {
            arena.Step(1);
            arena.Velocity(monster).Should().Be(new Vector2(Push * scale, 0f), "tick {0} of the push", tick);
        }

        arena.Position(monster).X.Should().BeApproximately(start + (Push * scale * TickSeconds * 5f), 0.01f);
        arena.Step(1);
        arena.Velocity(monster).X.Should().BeLessThan(0f, "the push is over, so it chases again");
        arena.World.Entities.HasComponent<KnockbackComponent>(monster).Should().BeFalse();
    }

    [Theory]
    [InlineData("wild_slime", MonsterRank.Boss)]
    [InlineData("crimson_overlord", MonsterRank.Boss)]
    public void Knockback_Boss_IsNotPushed(string id, MonsterRank rank)
    {
        Arena arena = new();
        Entity boss = arena.SpawnChaser(id, new Vector2(400f, 320f), rank);
        arena.Step(2);

        arena.Hit(boss, Vector2.UnitX * Push);
        arena.Step(1);

        arena.Velocity(boss).X.Should().BeLessThan(0f);
    }

    [Fact]
    public void Knockback_RootedMonster_IsNotPushed()
    {
        Arena arena = new();
        Entity monster = arena.SpawnChaser("wild_slime", new Vector2(400f, 320f), MonsterRank.Normal);
        StatusEffectLoader.ShippedDefaults().TryGetByKey("slimed", out StatusEffectDefinition root).Should().BeTrue();
        _ = arena.World.Entities.GetAttachmentStore<StatusEffectBuffer>().GetOrAdd(monster, static () => new StatusEffectBuffer())
            .ApplyOrRefresh(new StatusApplication(root, Entity.Null, StatusSource.Monster, 101, Level: 1).ToEffect(30, 0f));
        arena.Step(2);
        Vector2 start = arena.Position(monster);

        arena.Hit(monster, Vector2.UnitX * Push);
        arena.Step(3);

        arena.Position(monster).Should().Be(start);
    }

    [Theory]
    [InlineData(AttackPhase.Windup)]
    [InlineData(AttackPhase.Travel)]
    public void Knockback_LeapingMonster_LandsWhereTheLeapWasAimed(AttackPhase phase)
    {
        Arena arena = new();
        Entity monster = arena.SpawnChaser("wild_slime", new Vector2(500f, 320f), MonsterRank.Normal);
        Vector2 aim = new(420f, 320f);
        arena.BeginLeap(monster, "wild_slime", aim);
        while (arena.Attack(monster).Phase != phase)
        {
            arena.Step(1);
        }

        arena.Hit(monster, Vector2.UnitY * Push);
        while (arena.Attack(monster).Phase is AttackPhase.Windup or AttackPhase.Travel)
        {
            arena.Step(1);
        }

        Vector2.Distance(arena.Position(monster), aim).Should().BeLessThan(0.5f);
        arena.World.Entities.HasComponent<KnockbackComponent>(monster).Should().BeFalse();
    }

    [Fact]
    public void Knockback_TowardsAWall_StopsAtIt()
    {
        Arena arena = new();
        for (int y = 0; y < 20; y++)
        {
            arena.Walls.SetSolid(14, y, true); // x from 448
        }

        Entity monster = arena.SpawnChaser("wild_slime", new Vector2(436f, 320f), MonsterRank.Normal);

        arena.Hit(monster, Vector2.UnitX * 600f);
        arena.Step(5);

        arena.Position(monster).X.Should().BeInRange(436f, 448f - 8f + 0.01f);
    }

    [Fact]
    public void Knockback_NobodySteering_LeavesTheMonsterStill()
    {
        Arena arena = new();
        Entity monster = arena.World.SpawnEntity(new Vector2(300f, 300f), 8f);
        arena.World.Entities.SetVelocity(monster, new Velocity2D(Vector2.Zero));

        arena.Hit(monster, Vector2.UnitX * Push);
        arena.Step(6);

        arena.Velocity(monster).Should().Be(Vector2.Zero);
    }

    [Theory]
    [InlineData(0.46f, false)]
    [InlineData(0.45f, true)]
    [InlineData(0.2f, true)]
    public void Chase_Boss_IsFasterOnceEnraged(float healthFraction, bool enraged)
    {
        Arena arena = new();
        Entity boss = arena.SpawnChaser("crimson_overlord", new Vector2(600f, 320f), MonsterRank.Boss);
        HealthComponent health = arena.World.Entities.GetHealth(boss);
        arena.World.Entities.SetHealth(boss, new HealthComponent(health.Max * healthFraction, health.Max));

        arena.Step(1);

        MonsterDefinition def = arena.Catalog.GetDefinition(arena.Catalog.GetIndex("crimson_overlord"));
        float speed = arena.World.Entities.GetComponent<AiBrainComponent>(boss).MoveSpeed;
        arena.World.Entities.GetComponent<AiBrainComponent>(boss).State.Should().Be(AiState.Chase);
        arena.Velocity(boss).Length().Should().BeApproximately(speed * (enraged ? def.Enrage.SpeedMultiplier : 1f), 0.01f);
    }

    [Fact]
    public void Attack_FromChaseToStrike_KeepsItsRecordOfStatesAndTicks()
    {
        Arena arena = new();
        Entity monster = arena.SpawnChaser("wild_slime", new Vector2(420f, 320f), MonsterRank.Normal);

        arena.Record(monster, 90).Should().Equal(
            "0: Chase None",
            "28: Attack Windup",
            "40: Attack Travel",
            "50: Attack Active",
            "52: Attack Recovery",
            "66: Attack None",
            "67: Attack Windup",
            "75: Attack Travel",
            "78: Attack Active",
            "81: Attack Recovery");
    }

    [Fact]
    public void Attack_TargetStepsOutOfReachDuringWindup_HoldsTheAttackUntilTheWindupEnds()
    {
        Arena arena = new();
        Entity monster = arena.SpawnChaser("wild_slime", new Vector2(215f, 320f), MonsterRank.Normal);
        while (arena.Attack(monster).Phase != AttackPhase.Windup)
        {
            arena.Step(1);
        }

        arena.World.Entities.SetTransform(arena.Player, new Transform2D(new Vector2(40f, 40f)));

        while (arena.Attack(monster).Phase == AttackPhase.Windup)
        {
            arena.State(monster).Should().Be(AiState.Attack);
            arena.Step(1);
        }

        arena.Step(1);
        arena.State(monster).Should().Be(AiState.Chase);
    }

    /// <summary>An open 40 by 20 tile field with a player at (200, 320), run by the real creature systems.</summary>
    private sealed class Arena
    {
        private readonly SpawningConfig _config = CreatureTestData.LoadSpawning();
        private readonly CreatureSystems _systems;
        private ulong _tick;

        public Arena()
        {
            this.World = new WorldSimulation(tickRate: 30) { WorldPhysics = this.Walls };
            _systems = CreatureSystems.Register(
                this.World,
                this.Catalog,
                _config,
                new SpawnGround(new FixedBiomeSampler(BiomeKind.LushPlains), new Vector2(-1_000_000f, 0f)),
                TestGameplayKeys.Entropy(5UL),
                new CreatureHooks(new TestCreatureAttackEffects()));
            this.Player = this.World.SpawnEntity(new Vector2(200f, 320f), radius: 6f);
            this.World.Entities.SetCollider(this.Player, Collider2D.CreateCircle(6f) with { Layer = _config.TargetLayerMask });
            this.World.Entities.SetHealth(this.Player, new HealthComponent(1_000_000f, 1_000_000f));
        }

        public TileObstacleGrid Walls { get; } = new(40, 20);

        public WorldSimulation World { get; }

        public MonsterCatalog Catalog { get; } = CreatureTestData.LoadCatalog();

        public Entity Player { get; }

        public Entity SpawnChaser(string id, Vector2 position, MonsterRank rank)
        {
            ushort index = this.Catalog.GetIndex(id);
            ScaledMonsterStats stats = _systems.Spawner.Scaling.Compute(0f, isNight: false, this.Catalog.GetDefinition(index));
            Entity monster = MonsterFactory.Spawn(this.World, this.Catalog,
                new MonsterBirth(index, position, stats, _config.MonsterLayer, _config.TargetLayerMask) { Rank = rank });
            AiBrainComponent brain = this.World.Entities.GetComponent<AiBrainComponent>(monster);
            this.World.Entities.SetComponent(monster, brain with { State = AiState.Chase, TargetEntity = this.Player });
            return monster;
        }

        public AttackStateComponent Attack(Entity monster) => this.World.Entities.GetComponent<AttackStateComponent>(monster);

        public void BeginLeap(Entity monster, string species, Vector2 aim)
        {
            this.Catalog.GetAttackProfileRange(this.Catalog.GetIndex(species), out ushort first, out int count);
            ushort leap = first;
            while (_systems.Attacks.GetProfile(leap).Kind != AttackKind.Leap && leap < first + count - 1)
            {
                leap++;
            }

            AttackOrder order = new(leap, Entity.Null, 1f, _config.TargetLayerMask, Accuracy: 1f) { Point = aim };
            _systems.Attacks.TryBeginAttack(this.World, monster, in order, new FixedTickArgs(_tick, TickSeconds, _tick * TickSeconds)).Should().BeTrue();
        }

        // What MonsterDamage does to a surviving monster.
        public void Hit(Entity monster, Vector2 push) =>
            this.World.Entities.SetComponent(monster, new KnockbackComponent(push, KnockbackComponent.DurationTicks));

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.Events.ClearAll();
                this.World.Tick(new FixedTickArgs(_tick, TickSeconds, _tick * TickSeconds));
                _tick++;
            }
        }

        public AiState State(Entity entity) => this.World.Entities.GetComponent<AiBrainComponent>(entity).State;

        // One entry per change of the brain state or the attack phase, stamped with the tick it happened in.
        public List<string> Record(Entity monster, int ticks)
        {
            List<string> record = new();
            string last = string.Empty;
            for (int i = 0; i < ticks; i++)
            {
                this.Step(1);
                string now = $"{this.State(monster)} {this.Attack(monster).Phase}";
                if (now != last)
                {
                    record.Add($"{i}: {now}");
                    last = now;
                }
            }

            return record;
        }

        public Vector2 Position(Entity entity) => this.World.Entities.GetTransform(entity).Position;

        public Vector2 Velocity(Entity entity) => this.World.Entities.GetVelocity(entity).Linear;
    }
}
