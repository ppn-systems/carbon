// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Combat.Damage;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Test-only <see cref="IAttackEffects"/> for creature behavior and allocation suites: routes melee hits directly
/// through <see cref="CombatDamage.Apply"/> and resolves projectile launches instantaneously along their ray.
/// </summary>
internal sealed class TestCreatureAttackEffects : IAttackEffects
{
    public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) =>
        CombatDamage.Apply(world, attacker, victim, damage);

    public Entity LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);

        float range = request.Velocity.Length() * request.LifetimeTicks * (1f / 30f);
        if (range > 0.0001f)
        {
            Ray2D ray = new(request.Origin, request.Velocity, range);
            if (world.RaycastWorld(in ray, out WorldRaycastHit hit, request.TargetLayerMask, request.Owner))
            {
                _ = CombatDamage.Apply(world, request.Owner, hit.Entity, request.Damage);
            }
        }

        return Entity.Null;
    }
}
