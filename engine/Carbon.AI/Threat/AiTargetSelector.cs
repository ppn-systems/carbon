// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.AI.Threat;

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
        return FindClosestTarget(in context, aggroRadius, brain.TargetLayerMask);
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

    // A jump over the lava is not standing in it.
    private static bool IsWading(EntityRegistry entities, Entity candidate, Vector2 position, in AiActorTerrain terrain) =>
        terrain.BaseGrid is { } grid && grid.IsLavaAt(position) &&
        !(entities.TryGetComponent(candidate, out JumpComponent jump) && jump.IsAirborne);

    private static Entity FindClosestTarget(in AiStepContext context, float aggroRadius, uint targetLayerMask)
    {
        if (aggroRadius <= 0f)
        {
            return Entity.Null;
        }

        WorldSimulation world = context.World;
        Vector2 origin = context.Position;
        Span<Entity> scratch = context.AggroScratch;
        world.Overlaps.Circle(origin, aggroRadius, scratch, out int count, targetLayerMask);
        Entity best = Entity.Null;
        float bestDistSq = float.PositiveInfinity;

        for (int i = 0; i < count; i++)
        {
            Entity candidate = scratch[i];
            if (candidate == context.Entity || !IsValidLivingTarget(world.Entities, candidate))
            {
                continue;
            }

            Vector2 candidatePos = world.Entities.GetTransform(candidate).Position;
            if (context.Tactics.LurksInLava && !IsWading(world.Entities, candidate, candidatePos, in context.Terrain))
            {
                continue;
            }

            float dSq = Vector2.DistanceSquared(origin, candidatePos);
            // A land actor starts no fight it has no straight way to, such as across deep water; a swimmer's is its sight.
            if (dSq < bestDistSq &&
                (context.Terrain.IsWaterBound || WayClearance.HasStraightWay(world, context.Terrain.Mask, origin, candidatePos)) &&
                AiSight.HasLineOfSight(world, origin, candidatePos))
            {
                bestDistSq = dSq;
                best = candidate;
            }
        }

        return best;
    }
}
