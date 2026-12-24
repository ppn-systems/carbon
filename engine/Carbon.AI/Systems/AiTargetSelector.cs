// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>
/// Allocation-free threat-table and proximity target selection collaborator for <see cref="AiBehaviorSystem"/>.
/// </summary>
internal sealed class AiTargetSelector
{
    private readonly AiNavigationSteerer _steerer;

    public AiTargetSelector(AiNavigationSteerer steerer) => _steerer = steerer;

    public Entity SelectTarget(
        WorldSimulation world,
        EntityRegistry entities,
        EntityAttachmentStore<ThreatTable> threatStore,
        Entity aiEntity,
        Vector2 origin,
        in AiBrainComponent brain,
        in AiTacticsComponent tactics,
        in AiActorTerrain terrain,
        float aggroMultiplier,
        ulong tick,
        Span<Entity> scratch)
    {
        Entity threatTarget = SelectThreatTarget(entities, threatStore, aiEntity, Entity.Null, in tactics, tick);
        if (threatTarget.IsValid)
        {
            return threatTarget;
        }

        return this.FindClosestTarget(world, aiEntity, origin, brain.AggroRadius * aggroMultiplier, brain.TargetLayerMask, in terrain, scratch);
    }

    public static Entity SelectThreatTarget(
        EntityRegistry entities,
        EntityAttachmentStore<ThreatTable> threatStore,
        Entity aiEntity,
        Entity current,
        in AiTacticsComponent tactics,
        ulong tick)
    {
        if (threatStore.TryGet(aiEntity, out ThreatTable? threats))
        {
            return threats.SelectTarget(entities, current, tactics.ThreatSwitchMargin, tick);
        }

        return Entity.Null;
    }

    public static bool IsValidLivingTarget(EntityRegistry entities, Entity target) =>
        target.IsValid &&
        entities.IsAlive(target) &&
        entities.HasTransform(target) &&
        !entities.HasComponent<CreativeModeComponent>(target) &&
        !entities.HasComponent<UntargetableComponent>(target) &&
        (!entities.HasCollider(target) || !entities.GetCollider(target).IsTrigger) &&
        (!entities.HasHealth(target) || !entities.GetHealth(target).IsDead);

    private Entity FindClosestTarget(
        WorldSimulation world,
        Entity self,
        Vector2 origin,
        float aggroRadius,
        uint targetLayerMask,
        in AiActorTerrain terrain,
        Span<Entity> scratch)
    {
        if (aggroRadius <= 0f)
        {
            return Entity.Null;
        }

        world.OverlapCircle(origin, aggroRadius, scratch, out int count, targetLayerMask);
        Entity best = Entity.Null;
        float bestDistSq = float.PositiveInfinity;

        for (int i = 0; i < count; i++)
        {
            Entity candidate = scratch[i];
            if (candidate == self || !IsValidLivingTarget(world.Entities, candidate))
            {
                continue;
            }

            Vector2 candidatePos = world.Entities.GetTransform(candidate).Position;
            float dSq = Vector2.DistanceSquared(origin, candidatePos);
            if (dSq < bestDistSq && _steerer.HasLineOfSight(world, in terrain, origin, candidatePos))
            {
                bestDistSq = dSq;
                best = candidate;
            }
        }

        return best;
    }
}
