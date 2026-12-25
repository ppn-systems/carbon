// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Flee"/>: runs from the target until the episode is over.</summary>
internal sealed class FleeState : IAiState
{
    private readonly AiLocomotion _locomotion;

    public FleeState(AiLocomotion locomotion) => _locomotion = locomotion;

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        Vector2 position = context.Position;
        if (Vector2.DistanceSquared(position, brain.HomePosition) > context.LeashRadiusSquared ||
            !AiTargetSelector.IsValidLivingTarget(context.Entities, brain.TargetEntity))
        {
            Retreat.Begin(in context, ref brain);
            return;
        }

        if (brain.FleeRemainingTicks == 0)
        {
            brain = brain.Chasing(brain.TargetEntity);
            return;
        }

        Vector2 away = position - context.Entities.GetTransform(brain.TargetEntity).Position;
        float awayLengthSquared = away.LengthSquared();
        Vector2 direction = awayLengthSquared > 1e-6f ? away / MathF.Sqrt(awayLengthSquared) : Vector2.UnitX;
        float side = (context.Entity.Id & 1) == 0 ? 1f : -1f;
        Vector2 velocity = Vector2.Zero;
        SteeredBody body = SteeredBody.Of(context.Entities, context.Entity, position);
        if (OpenDirection.TryFind(context.World, in body, direction, OpenDirection.ProbeDistance, side, out Vector2 open))
        {
            velocity = open * (brain.MoveSpeed * (AiLocomotion.GroundSpeed(in context) * context.StatusSpeedScale));
        }

        _locomotion.Walk(in context, velocity);
        brain = brain with { FleeRemainingTicks = brain.FleeRemainingTicks - 1 };
    }
}
