// Copyright (c) 2026 PPN Systems. All rights reserved.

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

/// <summary>A hit may end the attacker; the attacks of the others go on as if nothing happened.</summary>
public sealed class AttackerEndedByItsHitTests : IAttackEffects
{
    private const float Dt = 0.05f;
    private const uint VictimLayer = 2;

    private int _hits;

    [Fact]
    public void Update_AttackerDespawnedByItsOwnHit_StrikesNobodyElseAndLeavesTheOtherAttacksAlone()
    {
        AttackProfile blow = new()
        {
            Kind = AttackKind.Melee,
            MaxRange = 30f,
            ActiveTicks = 2,
            RecoveryTicks = 5,
            DamageMultiplier = 1f,
            AreaRadius = 26f,
            HalfAngleRadians = 1f
        };
        AttackProfile slow = blow with { WindupTicks = 10 };
        AttackSystem attacks = new([blow, slow], this);
        WorldSimulation world = new(tickRate: 20);
        world.RegisterSystem(attacks);
        Entity striker = world.SpawnEntity(Vector2.Zero, radius: 6f);
        Entity second = world.SpawnEntity(new Vector2(0f, 500f), radius: 6f);
        Entity third = world.SpawnEntity(new Vector2(0f, 900f), radius: 6f);
        SpawnVictim(world, new Vector2(18f, -4f));
        SpawnVictim(world, new Vector2(18f, 4f));
        Begin(attacks, world, striker, profile: 0, damage: 10f);
        Begin(attacks, world, second, profile: 1, damage: 20f);
        Begin(attacks, world, third, profile: 1, damage: 30f);

        world.Tick(new FixedTickArgs(0, Dt, 0f));

        _hits.Should().Be(1);
        world.Entities.IsAlive(striker).Should().BeFalse();
        AttackStateComponent left = world.Entities.GetComponent<AttackStateComponent>(second);
        (left.Damage, left.ProfileId, left.PhaseElapsedTicks).Should().Be((20f, 1, 1U));
        left = world.Entities.GetComponent<AttackStateComponent>(third);
        (left.Damage, left.ProfileId, left.PhaseElapsedTicks).Should().Be((30f, 1, 1U));
    }

    bool IAttackEffects.ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage)
    {
        _hits++;
        world.DespawnEntity(attacker);
        return true;
    }

    void IAttackEffects.LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
    {
    }

    private static void SpawnVictim(WorldSimulation world, Vector2 position)
    {
        Entity victim = world.SpawnEntity(position, radius: 5f);
        world.Entities.SetCollider(victim, Collider2D.CreateCircle(5f) with { Layer = VictimLayer });
    }

    private static void Begin(AttackSystem attacks, WorldSimulation world, Entity attacker, ushort profile, float damage)
    {
        AttackOrder order = new(profile, Entity.Null, damage, VictimLayer, Accuracy: 1f) { Point = new Vector2(100f, 0f) };
        attacks.TryBeginAttack(world, attacker, in order, new FixedTickArgs(0, Dt, 0f)).Should().BeTrue();
    }
}
