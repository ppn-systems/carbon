// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Combat.Hitboxes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Attacks;

/// <summary>
/// Strikes whoever stands in an area of an attack, each once, and records them. When more stand there than the attack can
/// still strike, the nearest to the middle of the area are struck.
/// </summary>
internal sealed class AttackStrikes(IAttackEffects effects)
{
    // Everybody a query of the area can find, so that the nearest are among them.
    private const int MaxAreaTargets = 256;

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
        Span<Entity> candidates)
    {
        AttackHitList hits = state.Hits;
        int standing = 0;
        foreach (Entity candidate in candidates)
        {
            if (candidate != attacker && !hits.Contains(candidate))
            {
                candidates[standing++] = candidate;
            }
        }

        candidates = candidates[..standing];
        if (!hits.IsFull && standing > AttackHitList.Capacity - hits.Count)
        {
            PutNearestFirst(world, origin, candidates);
        }

        // A hit may end the attacker, and a blow of the dead reaches nobody else.
        for (int i = 0; i < candidates.Length && !hits.IsFull && world.Entities.IsAlive(attacker); i++)
        {
            Entity victim = candidates[i];
            if (effects.ApplyHit(world, attacker, victim, origin, state.Damage))
            {
                hits = hits.With(victim);
            }
        }

        return state with { Hits = hits };
    }

    private static void PutNearestFirst(WorldSimulation world, Vector2 origin, Span<Entity> entities)
    {
        Span<Ranged> ranged = stackalloc Ranged[entities.Length];
        for (int i = 0; i < entities.Length; i++)
        {
            ranged[i] = new Ranged(Vector2.DistanceSquared(world.Entities.GetTransform(entities[i]).Position, origin), entities[i]);
        }

        ranged.Sort();
        for (int i = 0; i < entities.Length; i++)
        {
            entities[i] = ranged[i].Entity;
        }
    }

    private readonly record struct Ranged(float DistanceSquared, Entity Entity) : IComparable<Ranged>
    {
        public int CompareTo(Ranged other)
        {
            int byDistance = this.DistanceSquared.CompareTo(other.DistanceSquared);
            return byDistance != 0 ? byDistance : (this.Entity.Id, this.Entity.Generation).CompareTo((other.Entity.Id, other.Entity.Generation));
        }
    }
}
