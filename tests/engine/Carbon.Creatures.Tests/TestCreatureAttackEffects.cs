// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Attacks;
using Carbon.Combat.Damage;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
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
    /// <summary>Gets how many shots it was asked to launch.</summary>
    public int Launches { get; private set; }

    public bool ApplyHit(WorldSimulation world, Entity attacker, Entity victim, Vector2 origin, float damage) =>
        CombatDamage.Apply(world, attacker, victim, damage);

    public void LaunchProjectile(WorldSimulation world, in ProjectileLaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Launches++;

        float range = request.Velocity.Length() * request.LifetimeTicks * (1f / 30f);
        if (range > 0.0001f && TryFindVictim(world, in request, range, out Entity victim))
        {
            _ = CombatDamage.Apply(world, request.Owner, victim, request.Damage);
        }
    }

    // The nearest circle the shot crosses before it meets a wall.
    private static bool TryFindVictim(WorldSimulation world, in ProjectileLaunchRequest request, float range, out Entity victim)
    {
        Ray2D ray = new(request.Origin, request.Velocity, range);
        float nearest = world.WorldPhysics is { } physics && physics.RaycastSight(in ray, out RaycastHit2D wall) ? wall.Distance : range;
        victim = Entity.Null;
        Span<Entity> candidates = stackalloc Entity[32];
        world.Overlaps.Circle(request.Origin, range, candidates, out int count, request.TargetLayerMask);
        for (int i = 0; i < count; i++)
        {
            Entity candidate = candidates[i];
            Circle2D body = new(world.Entities.GetTransform(candidate).Position, world.Entities.GetCollider(candidate).Radius);
            if (candidate != request.Owner && Raycaster2D.IntersectCircle(in ray, in body, out RaycastHit2D hit) && hit.Distance <= nearest)
            {
                nearest = hit.Distance;
                victim = candidate;
            }
        }

        return victim.IsValid;
    }
}
