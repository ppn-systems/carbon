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
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>The ground a lingering spell leaves burning.</summary>
public sealed class BurningGroundTests
{
    private const float Dt = 1f / 30f;
    private const uint VictimLayer = 2;

    private static readonly AttackProfile s_ring = new()
    {
        Kind = AttackKind.Spell,
        MaxRange = 300f,
        WindupTicks = 3,
        ActiveTicks = 1,
        RecoveryTicks = 2,
        CooldownTicks = 600,
        DamageMultiplier = 1f,
        AreaRadius = 40f,
        Shape = AttackAreaShape.Circle,
        LingerTicks = 40,
        LingerPulseTicks = 10,
        LingerDamageMultiplier = 0.25f,
    };

    [Fact]
    public void Spell_WithLinger_StrikesWhoStandsInItAtEveryPulseUntilItBurnsOut()
    {
        Rig rig = new(s_ring);
        Entity victim = rig.Victim(new Vector2(100f, 0f));
        rig.Cast(victim);

        rig.Run(80);

        rig.Hits.Should().Equal(
            [(3, 20f), (13, 5f), (23, 5f), (33, 5f), (43, 5f)],
            "the strike first, then a quarter of it every ten ticks for forty");
        rig.Attacks.BurningCount.Should().Be(0);
    }

    [Fact]
    public void Spell_WithLinger_StrikesWhoStepsInLaterAndNobodyOutside()
    {
        Rig rig = new(s_ring);
        Entity target = rig.Victim(new Vector2(100f, 0f));
        Entity late = rig.Victim(new Vector2(400f, 0f));
        rig.Cast(target);
        rig.Run(5);
        rig.Move(target, new Vector2(400f, 200f));
        rig.Move(late, new Vector2(100f, 10f));

        rig.Run(40);

        rig.Victims.Should().NotBeEmpty();
        rig.Victims.GetRange(1, rig.Victims.Count - 1).Should().OnlyContain(v => v == late);
    }

    [Fact]
    public void Burning_OfAnAttackerThatIsGone_GoesOut()
    {
        Rig rig = new(s_ring);
        Entity victim = rig.Victim(new Vector2(100f, 0f));
        rig.Cast(victim);
        rig.Run(5);

        rig.World.DespawnEntity(rig.Attacker);
        rig.Run(20);

        rig.Attacks.BurningCount.Should().Be(0);
        rig.Hits.Should().ContainSingle();
    }

    [Fact]
    public void Step_WithBurningGround_AllocatesNothing()
    {
        Rig rig = new(s_ring with { LingerTicks = 100_000 }, record: false);
        Entity victim = rig.Victim(new Vector2(100f, 0f));
        rig.Cast(victim);
        rig.Run(20);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 50, _ => rig.Run(1));

        window.Bytes.Should().Be(0);
        rig.Attacks.BurningCount.Should().Be(1);
    }

    [Theory]
    [InlineData(0u, 0.2f)]
    [InlineData(50u, 0.2f)]
    [InlineData(10u, 0f)]
    public void Validate_ALingerThatCannotBurn_IsRejected(uint pulse, float share)
    {
        AttackProfile profile = s_ring with { LingerPulseTicks = pulse, LingerDamageMultiplier = share };

        Action validate = profile.Validate;

        validate.Should().Throw<ArgumentException>().WithMessage("*linger*");
    }

    private sealed class Rig : IAttackEffects
    {
        private readonly bool _record;
        private ulong _tick;

        public Rig(AttackProfile profile, bool record = true)
        {
            _record = record;
            this.World = new WorldSimulation(tickRate: 30);
            this.Attacks = new AttackSystem([profile], this);
            this.World.RegisterSystem(this.Attacks);
            this.Attacker = this.World.SpawnEntity(Vector2.Zero, radius: 6f);
            this.World.Entities.SetVelocity(this.Attacker, new Velocity2D(Vector2.Zero));
        }

        public WorldSimulation World { get; }

        public AttackSystem Attacks { get; }

        public Entity Attacker { get; }

        public List<(int Tick, float Damage)> Hits { get; } = [];

        public List<Entity> Victims { get; } = [];

        public Entity Victim(Vector2 at)
        {
            Entity victim = this.World.SpawnEntity(at, radius: 5f);
            this.World.Entities.SetCollider(victim, Collider2D.CreateCircle(5f) with { Layer = VictimLayer });
            return victim;
        }

        public void Move(Entity entity, Vector2 to) => this.World.Entities.SetTransform(entity, new Transform2D(to));

        public void Cast(Entity target)
        {
            AttackOrder order = new(0, target, 20f, VictimLayer, Accuracy: 1f);
            this.Attacks.TryBeginAttack(this.World, this.Attacker, in order, new FixedTickArgs(_tick, Dt, _tick * Dt)).Should().BeTrue();
        }

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                this.World.Events.ClearAll();
                this.World.Tick(new FixedTickArgs(_tick, Dt, _tick * Dt));
                _tick++;
            }
        }

        public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
        {
            if (_record)
            {
                this.Hits.Add(((int)_tick, damage));
                this.Victims.Add(victim);
            }

            return true;
        }

        public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
        {
        }
    }
}
