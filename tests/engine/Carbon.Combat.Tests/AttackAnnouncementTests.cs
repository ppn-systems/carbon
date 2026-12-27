// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>What is said of an attack, and when (ADR-158): the aim is told again when it locks.</summary>
public sealed class AttackAnnouncementTests
{
    private static readonly AttackProfile s_swing = new()
    {
        Kind = AttackKind.Melee,
        MaxRange = 100f,
        WindupTicks = 18,
        TravelTicks = 3,
        ActiveTicks = 2,
        CooldownTicks = 60,
        AreaRadius = 60f,
        HalfAngleRadians = 0.5f,
    };

    private static readonly AttackProfile s_volley = new()
    {
        Kind = AttackKind.Projectile,
        MaxRange = 300f,
        WindupTicks = 20,
        ActiveTicks = 1,
        CooldownTicks = 60,
        ProjectileSpeed = 300f,
        ProjectileRadius = 2f,
        ProjectileCount = 3,
        SpreadDegrees = 40f,
    };

    [Fact]
    public void A_swing_at_a_runner_is_announced_where_it_strikes()
    {
        Fight fight = new(s_swing, hero: new Vector2(40f, 0f), velocity: new Vector2(0f, 180f));

        fight.Run(23);

        AttackPhaseChangedEvent[] windups = [.. fight.Words.FindAll(w => w.Phase == AttackPhase.Windup)];
        windups.Should().HaveCount(2, "the start, and the aim when it locks");
        AttackPhaseChangedEvent strike = fight.Words.Find(w => w.Phase == AttackPhase.Active);
        windups[1].Direction.Should().Be(strike.Direction);
        windups[1].Direction.Should().NotBe(windups[0].Direction, "it turned with the runner after the first word");
        windups[1].Progress.Should().BeApproximately(
            (float)(fight.TickOf(windups[1]) + 1) / windups[1].PhaseDurationTicks, 1e-5f, "a share of the wind-up, not of the whole attack");
        windups[1].PhaseDurationTicks.Should().Be(s_swing.WindupTicks);
    }

    [Fact]
    public void A_locked_shot_flies_where_it_was_announced()
    {
        Fight fight = new(s_volley, hero: new Vector2(150f, 0f), velocity: new Vector2(0f, 180f));

        fight.Run(22);

        AttackPhaseChangedEvent[] windups = [.. fight.Words.FindAll(w => w.Phase == AttackPhase.Windup)];
        windups.Should().HaveCount(2);
        windups[1].HalfAngleRadians.Should().BeApproximately(20f * MathF.PI / 180f, 1e-5f, "half the fan");
        fight.Launches.Should().HaveCount(3);
        Vector2 middle = Vector2.Normalize(fight.Launches[1].Velocity);
        Vector2.Dot(middle, windups[1].Direction).Should().BeGreaterThan(0.9999f);
        Vector2.Dot(Vector2.Normalize(fight.Launches[2].Velocity), middle).Should()
            .BeApproximately(MathF.Cos(windups[1].HalfAngleRadians), 1e-4f, "the outer shot flies on the outer line");
        fight.LaunchTick.Should().BeGreaterThan(fight.TickOf(windups[1]) + 2, "the line stands for a moment before the shot");
    }

    public static TheoryData<AttackKind, float, AttackAreaShape> Unfollowing() => new()
    {
        { AttackKind.Spell, 0.5f, AttackAreaShape.Circle },
        { AttackKind.Spell, 0.5f, AttackAreaShape.Cone },
        { AttackKind.Melee, MathF.PI, AttackAreaShape.Circle },
        { AttackKind.Leap, 0f, AttackAreaShape.Circle },
    };

    [Theory]
    [MemberData(nameof(Unfollowing))]
    public void An_attack_that_never_follows_is_announced_once(AttackKind kind, float halfAngle, AttackAreaShape shape)
    {
        AttackProfile profile = s_swing with { Kind = kind, HalfAngleRadians = halfAngle, Shape = shape, AreaRadius = 100f };
        Fight fight = new(profile, hero: new Vector2(40f, 0f), velocity: new Vector2(0f, 180f));

        fight.Run(23);

        fight.Words.FindAll(w => w.Phase == AttackPhase.Windup).Should().ContainSingle();
        AttackPhaseChangedEvent start = fight.Words[0];
        AttackPhaseChangedEvent strike = fight.Words.Find(w => w.Phase == AttackPhase.Active);
        strike.Direction.Should().Be(start.Direction);
        strike.TargetPosition.Should().Be(start.TargetPosition);
    }

    [Theory]
    [InlineData(60f, 0f)]
    [InlineData(-60f, 0f)]
    [InlineData(0f, 60f)]
    public void A_slam_strikes_all_round_and_reaches_whoever_started_it(float x, float y)
    {
        AttackProfile slam = s_swing with { MaxRange = 60f, AreaRadius = 60f, HalfAngleRadians = MathF.PI };
        Fight fight = new(slam, hero: new Vector2(x, y), velocity: Vector2.Zero);

        fight.Run(23);

        slam.StrikesAllRound.Should().BeTrue();
        fight.Hits.Should().ContainSingle();
    }

    [Fact]
    public void A_slam_that_reaches_less_far_than_it_starts_from_is_refused()
    {
        AttackProfile slam = s_swing with { MaxRange = 70f, AreaRadius = 60f, HalfAngleRadians = MathF.PI };

        Action build = () => _ = new AttackSystem([slam], new Fight(s_swing, new Vector2(40f, 0f), Vector2.Zero));

        build.Should().Throw<ArgumentException>().WithMessage("*slam must reach*");
    }

    // One attack at a hero who runs on, in a world of its own.
    private sealed class Fight : IAttackEffects
    {
        private const float Dt = 1f / FixedTickClock.WorldTickRate;

        private readonly WorldSimulation _world = new(FixedTickClock.WorldTickRate);
        private readonly AttackSystem _attacks;
        private readonly List<int> _wordTicks = [];
        private ulong _tick;

        public Fight(AttackProfile profile, Vector2 hero, Vector2 velocity)
        {
            _attacks = new AttackSystem([profile], this);
            _world.RegisterSystem(_attacks);
            Entity attacker = _world.SpawnEntity(Vector2.Zero, radius: 8f);
            _world.Entities.SetVelocity(attacker, new Velocity2D(Vector2.Zero));
            Entity target = _world.SpawnEntity(hero, radius: 7f);
            _world.Entities.SetCollider(target, Collider2D.CreateCircle(7f) with { Layer = 2 });
            _world.Entities.SetVelocity(target, new Velocity2D(velocity));
            AttackOrder order = new(0, target, 10f, 2u, Accuracy: 1f);
            _attacks.TryBeginAttack(_world, attacker, in order, new FixedTickArgs(0, Dt, 0d)).Should().BeTrue();
            this.Collect();
        }

        public List<AttackPhaseChangedEvent> Words { get; } = [];

        public List<ProjectileLaunchRequest> Launches { get; } = [];

        public List<Entity> Hits { get; } = [];

        public int LaunchTick { get; private set; }

        public int TickOf(AttackPhaseChangedEvent word) => _wordTicks[this.Words.IndexOf(word)];

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _world.Tick(new FixedTickArgs(_tick, Dt, _tick * Dt));
                this.Collect();
                _tick++;
            }
        }

        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
        {
            this.Hits.Add(victim);
            return true;
        }

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
        {
            this.Launches.Add(request);
            this.LaunchTick = (int)_tick;
        }

        private void Collect()
        {
            foreach (AttackPhaseChangedEvent word in _world.Events.Read<AttackPhaseChangedEvent>())
            {
                this.Words.Add(word);
                _wordTicks.Add((int)_tick);
            }

            _world.Events.ClearAll();
        }
    }
}
