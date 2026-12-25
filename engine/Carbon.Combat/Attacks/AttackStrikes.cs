// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Hitboxes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>Strikes whoever stands in an area of an attack, each once, and records them.</summary>
internal sealed class AttackStrikes(IAttackEffects effects)
{
    private const int MaxAreaTargets = 32;

    /// <summary>Strikes the arc ahead of the attack.</summary>
    public AttackStateComponent Arc(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        Vector2 origin,
        float radius,
        float halfAngle)
    {
        Span<Entity> candidates = stackalloc Entity[MaxAreaTargets];
        HitboxQuery.QueryArc(world, origin, state.Direction, radius, halfAngle, candidates, out int count, state.TargetLayerMask, attacker);
        return this.Hit(world, attacker, in state, origin, candidates[..count]);
    }

    /// <summary>Strikes the circle around <paramref name="center"/>.</summary>
    public AttackStateComponent Circle(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        Vector2 center,
        float radius)
    {
        Span<Entity> candidates = stackalloc Entity[MaxAreaTargets];
        world.Overlaps.Circle(center, radius, candidates, out int count, state.TargetLayerMask);
        return this.Hit(world, attacker, in state, center, candidates[..count]);
    }

    private AttackStateComponent Hit(
        WorldSimulation world,
        Entity attacker,
        in AttackStateComponent state,
        Vector2 origin,
        ReadOnlySpan<Entity> candidates)
    {
        AttackHitList hits = state.Hits;

        // A hit may end the attacker, and a blow of the dead reaches nobody else.
        for (int i = 0; i < candidates.Length && !hits.IsFull && world.Entities.IsAlive(attacker); i++)
        {
            Entity victim = candidates[i];
            if (victim == attacker || hits.Contains(victim))
            {
                continue;
            }

            if (effects.ApplyHit(world, attacker, victim, origin, state.Damage))
            {
                hits = hits.With(victim);
            }
        }

        return state with { Hits = hits };
    }
}
