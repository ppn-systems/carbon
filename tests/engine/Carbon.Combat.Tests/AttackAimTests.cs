// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Combat.Attacks;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>Where each kind of attack is aimed on a target that runs past, and for how long it follows it.</summary>
public sealed class AttackAimTests
{
    private const float Dt = 0.05f;
    private const uint VictimLayer = 2;

    private static readonly Vector2 s_run = new(0f, 100f);

    [Theory]
    [InlineData(AttackKind.Projectile, AttackAreaShape.Circle, 4U, 0.35f)] // flight 100/400 + half of the 0.2 s left
    [InlineData(AttackKind.Projectile, AttackAreaShape.Circle, 40U, 0.55f)] // the cap of a shot
    [InlineData(AttackKind.Melee, AttackAreaShape.Circle, 4U, 0.11f)] // 55 % of the time left
    [InlineData(AttackKind.Melee, AttackAreaShape.Circle, 40U, 0.25f)]
    [InlineData(AttackKind.Spell, AttackAreaShape.Cone, 4U, 0.11f)] // a cone is aimed like a blow
    [InlineData(AttackKind.Spell, AttackAreaShape.Circle, 4U, 0.14f)] // 70 % of the time left
    [InlineData(AttackKind.Spell, AttackAreaShape.Circle, 40U, 0.55f)]
    [InlineData(AttackKind.Leap, AttackAreaShape.Circle, 4U, 0.14f)]
    [InlineData(AttackKind.Leap, AttackAreaShape.Circle, 40U, 0.55f)]
    public void Start_OnARunner_LeadsItByTheNumbersOfTheKindAndTheShareOfTheAttacker(
        AttackKind kind, AttackAreaShape shape, uint windupTicks, float fullLeadSeconds)
    {
        foreach (float accuracy in (ReadOnlySpan<float>)[0f, 0.5f, 1f])
        {
            Range range = new(Profile(kind, shape, windupTicks));

            range.Begin(accuracy);

            range.Attack.TargetPosition.X.Should().Be(100f);
            range.Attack.TargetPosition.Y.Should().BeApproximately(s_run.Y * fullLeadSeconds * accuracy, 0.001f);
            Vector2.Distance(range.Attack.Direction, Vector2.Normalize(range.Attack.TargetPosition)).Should().BeLessThan(1e-5f);
        }
    }

    [Fact]
    public void Start_OnATargetThatCreeps_AimsWhereItStands()
    {
        Range range = new(Profile(AttackKind.Projectile, AttackAreaShape.Circle, 4U), run: new Vector2(0f, 1f));

        range.Begin(1f);

        range.Attack.TargetPosition.Should().Be(new Vector2(100f, 0f));
    }

    [Theory]
    [InlineData(AttackKind.Projectile, AttackAreaShape.Circle, 8U)] // eight tenths
    [InlineData(AttackKind.Melee, AttackAreaShape.Circle, 6U)] // six tenths
    [InlineData(AttackKind.Spell, AttackAreaShape.Cone, 0U)] // marked at the start
    [InlineData(AttackKind.Spell, AttackAreaShape.Circle, 0U)] // marked at the start
    [InlineData(AttackKind.Leap, AttackAreaShape.Circle, 0U)]
    public void Windup_OfEachKind_FollowsTheTargetForItsShareOfTheWindup(AttackKind kind, AttackAreaShape shape, uint followedTicks)
    {
        Range range = new(Profile(kind, shape, windupTicks: 10U));
        range.Begin(1f);
        Vector2 aim = range.Attack.TargetPosition;
        uint followed = 0;

        for (uint tick = 0; tick < 10; tick++)
        {
            range.Step();
            followed += range.Attack.TargetPosition != aim ? 1U : 0U;
            aim = range.Attack.TargetPosition;
        }

        followed.Should().Be(followedTicks);
    }

    [Theory]
    [InlineData(AttackKind.Projectile, 0.25f + (9 * 0.05f * 0.5f))]
    [InlineData(AttackKind.Melee, 9 * 0.05f * 0.55f)]
    public void Windup_WhileItFollows_AimsAsWellAsTheAttackStarted(AttackKind kind, float fullLeadSeconds)
    {
        Range range = new(Profile(kind, AttackAreaShape.Circle, windupTicks: 10U));
        range.Begin(0.5f);
        Vector2 seen = range.TargetPosition;

        range.Step();

        float distance = Vector2.Distance(Vector2.Zero, seen);
        float expected = kind == AttackKind.Projectile ? MathF.Min(0.55f, fullLeadSeconds + ((distance - 100f) / 400f)) : fullLeadSeconds;
        range.Attack.TargetPosition.Y.Should().BeApproximately(seen.Y + (s_run.Y * expected * 0.5f), 0.01f);
    }

    private static AttackProfile Profile(AttackKind kind, AttackAreaShape shape, uint windupTicks) => new()
    {
        Kind = kind,
        Shape = shape,
        MaxRange = 300f,
        WindupTicks = windupTicks,
        TravelTicks = 2,
        ActiveTicks = 1,
        RecoveryTicks = 1,
        DamageMultiplier = 1f,
        AreaRadius = 20f,
        HalfAngleRadians = 1f,
        ProjectileSpeed = 400f,
        ProjectileRadius = 2f
    };

    /// <summary>An attacker at the origin and a target that starts 100 to the east and runs.</summary>
    private sealed class Range : IAttackEffects
    {
        private readonly WorldSimulation _world = new(tickRate: 20);
        private readonly AttackSystem _attacks;
        private readonly Entity _attacker;
        private readonly Entity _target;
        private ulong _tick;

        public Range(AttackProfile profile, Vector2? run = null)
        {
            _attacks = new AttackSystem([profile], this);
            _world.RegisterSystem(_attacks);
            _attacker = _world.SpawnEntity(Vector2.Zero, radius: 6f);
            _target = _world.SpawnEntity(new Vector2(100f, 0f), radius: 5f);
            _world.Entities.SetVelocity(_target, new Velocity2D(run ?? s_run));
        }

        public AttackStateComponent Attack => _world.Entities.GetComponent<AttackStateComponent>(_attacker);

        public Vector2 TargetPosition => _world.Entities.GetTransform(_target).Position;

        public void Begin(float accuracy)
        {
            AttackOrder order = new(0, _target, 1f, VictimLayer, accuracy);
            _attacks.TryBeginAttack(_world, _attacker, in order, new FixedTickArgs(_tick, Dt, 0f)).Should().BeTrue();
        }

        public void Step()
        {
            _world.Tick(new FixedTickArgs(_tick, Dt, _tick * Dt));
            _tick++;
        }

        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) => true;

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
        {
        }
    }
}
