// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Patrol"/>: walks from point to point around home, looking out.</summary>
internal sealed class PatrolState : IAiState
{
    private const uint WaitTicks = 20;
    private const float PaceShare = 0.6f;

    private readonly Lookout _lookout;
    private readonly AiLocomotion _locomotion;
    private readonly AiNavigationSteerer _steerer;

    public PatrolState(Lookout lookout, AiLocomotion locomotion, AiNavigationSteerer steerer)
    {
        _lookout = lookout;
        _locomotion = locomotion;
        _steerer = steerer;
    }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        if (_lookout.TryAct(in context, ref brain))
        {
            return;
        }

        if (brain.PatrolRadius <= 0f || brain.MoveSpeed <= 0f)
        {
            AiLocomotion.Stop(context.World, context.Entity);
            return;
        }

        if (brain.PatrolWaitTicks > 0)
        {
            AiLocomotion.Stop(context.World, context.Entity);
            brain = brain with { PatrolWaitTicks = brain.PatrolWaitTicks - Math.Min(context.ElapsedTicks, brain.PatrolWaitTicks) };
            return;
        }

        Vector2 position = context.Position;
        float speed = brain.MoveSpeed * PaceShare * (AiLocomotion.GroundSpeed(in context) * context.StatusSpeedScale);

        // An actor that thinks every few ticks walks on between them: closer than that step counts as arrived, or it
        // would pass the waypoint and turn back for ever.
        float arrivalRadius = context.ElapsedTicks > 1
            ? MathF.Max(AiNavigationSteerer.PatrolArrivalRadius, speed * context.DeltaTime)
            : AiNavigationSteerer.PatrolArrivalRadius;
        if (_steerer.TryGetPatrolDirection(context.World, position, context.EntityRadius, brain.PatrolDestination, arrivalRadius, in context.Terrain, out Vector2 direction))
        {
            _locomotion.Walk(in context, direction * speed);
            return;
        }

        Vector2 chosen = _steerer.SelectPatrolWaypoint(
            context.World,
            context.Entity,
            position,
            context.EntityRadius,
            brain.HomePosition,
            brain.PatrolRadius,
            in context.Terrain,
            context.TickIndex);
        AiLocomotion.Stop(context.World, context.Entity);
        brain = brain with
        {
            PatrolDestination = chosen,
            PatrolWaitTicks = WaitTicks
        };
    }
}
