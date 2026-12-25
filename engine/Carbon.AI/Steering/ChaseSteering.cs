// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.AI.Tactics;

namespace Carbon.AI.Steering;

/// <summary>Which way a chaser goes: round what is in the way, onto its slot of the ring, or wide on a flank.</summary>
internal sealed class ChaseSteering
{
    private const uint RepathIntervalTicks = 10;
    private const float SurroundEngageRingFactor = 6f;
    private const float FlankShare = 0.20f;

    private readonly PathFollower _paths;
    private readonly CrowdSeparation _crowd;

    public ChaseSteering(PathFollower paths, CrowdSeparation crowd)
    {
        _paths = paths;
        _crowd = crowd;
    }

    public Vector2 Direction(in AiStepContext context, Vector2 targetPosition, bool hasClearance, ref AiBrainComponent brain)
    {
        Vector2 position = context.Position;
        Vector2 toTarget = targetPosition - position;
        float distanceSquared = toTarget.LengthSquared();
        Vector2 direct = distanceSquared > 1e-6f ? toTarget / MathF.Sqrt(distanceSquared) : Vector2.Zero;

        Vector2 desired;
        if (!hasClearance && context.Terrain.EntityGrid is not null)
        {
            desired = _paths.TryFollow(in context, targetPosition, RepathIntervalTicks, ref brain, out Vector2 along) ? along : direct;
        }
        else
        {
            PathFollower.Drop(in context);
            desired = this.InTheOpen(in context, targetPosition, hasClearance, distanceSquared, direct, in brain);
        }

        if (desired == Vector2.Zero)
        {
            return Vector2.Zero;
        }

        Vector2 combined = desired + _crowd.PushOn(context.World, context.Entity, position, context.NeighborScratch);
        float combinedLengthSquared = combined.LengthSquared();
        return combinedLengthSquared > 1e-6f ? combined / MathF.Sqrt(combinedLengthSquared) : desired;
    }

    private Vector2 InTheOpen(
        in AiStepContext context,
        Vector2 targetPosition,
        bool hasClearance,
        float distanceSquared,
        Vector2 direct,
        in AiBrainComponent brain)
    {
        float ring = context.Tactics.SurroundRadius;
        float flankThreshold = brain.AttackRange * 1.6f;
        float surroundEngage = MathF.Max(brain.AttackRange * 2f, ring * SurroundEngageRingFactor);
        if (ring > 0f && hasClearance && distanceSquared <= surroundEngage * surroundEngage)
        {
            // Melee packs claim distinct slots on a ring around the target instead of converging on one point.
            Vector2 slot = AiSteering.ComputeSurroundPoint(
                context.World,
                context.Entity,
                context.Position,
                brain.TargetEntity,
                targetPosition,
                ring,
                context.NeighborScratch);
            Vector2 toSlot = slot - context.Position;
            float toSlotSquared = toSlot.LengthSquared();
            return toSlotSquared > 1f ? toSlot / MathF.Sqrt(toSlotSquared) : direct;
        }

        if (hasClearance && distanceSquared > flankThreshold * flankThreshold && direct != Vector2.Zero)
        {
            float side = (context.Entity.Id & 1) == 0 ? 1f : -1f;
            return direct + (new Vector2(-direct.Y, direct.X) * (side * FlankShare));
        }

        return direct;
    }
}
