// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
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
    /// <summary>Whom an actor with nobody to fight takes on: whom it holds something against, else whoever it sees.</summary>
    public Entity SelectTarget(in AiStepContext context, in AiBrainComponent brain)
    {
        Entity threatTarget = this.SelectThreatTarget(in context, Entity.Null);
        if (threatTarget.IsValid)
        {
            return threatTarget;
        }

        float aggroRadius = brain.AggroRadius * (context.AggroMultiplier * context.DetectionScale);
        return FindClosestTarget(context.World, context.Entity, context.Position, aggroRadius, brain.TargetLayerMask, in context.Terrain, context.AggroScratch);
    }

    /// <summary>Whom the actor's threat table picks over <paramref name="current"/>.</summary>
    public Entity SelectThreatTarget(in AiStepContext context, Entity current) =>
        context.Entities.GetAttachmentStore<ThreatTable>().TryGet(context.Entity, out ThreatTable? threats)
            ? threats.SelectTarget(context.Entities, current, context.Tactics.ThreatSwitchMargin, context.TickIndex)
            : Entity.Null;

    public static bool IsValidLivingTarget(EntityRegistry entities, Entity target) =>
        target.IsValid &&
        entities.IsAlive(target) &&
        entities.HasTransform(target) &&
        !entities.HasComponent<CreativeModeComponent>(target) &&
        !entities.HasComponent<UntargetableComponent>(target) &&
        (!entities.HasCollider(target) || !entities.GetCollider(target).IsTrigger) &&
        (!entities.HasHealth(target) || !entities.GetHealth(target).IsDead);

    private static Entity FindClosestTarget(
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

        world.Overlaps.Circle(origin, aggroRadius, scratch, out int count, targetLayerMask);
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
            // A land actor starts no fight it has no straight way to, such as across deep water; a swimmer's is its sight.
            if (dSq < bestDistSq &&
                (terrain.IsWaterBound || WayClearance.HasStraightWay(world, terrain.Mask, origin, candidatePos)) &&
                AiSight.HasLineOfSight(world, origin, candidatePos))
            {
                bestDistSq = dSq;
                best = candidate;
            }
        }

        return best;
    }
}
