// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Systems;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Patrol"/>: walks from point to point around home, looking out.</summary>
internal sealed class PatrolState : IAiState
{
    private const float PaceShare = 0.6f;

    private readonly Lookout _lookout;
    private readonly AiLocomotion _locomotion;
    private readonly PatrolSteering _steering;

    public PatrolState(Lookout lookout, AiLocomotion locomotion, PatrolSteering steering)
    {
        _lookout = lookout;
        _locomotion = locomotion;
        _steering = steering;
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

        float speed = brain.MoveSpeed * PaceShare * (AiLocomotion.GroundSpeed(in context) * context.StatusSpeedScale);

        // An actor that thinks every few ticks walks on between them: closer than that step counts as arrived, or it
        // would pass the waypoint and turn back for ever.
        float arrivalRadius = context.ElapsedTicks > 1
            ? MathF.Max(PatrolSteering.ArrivalRadius, speed * context.DeltaTime)
            : PatrolSteering.ArrivalRadius;
        if (_steering.TryGetDirection(in context, brain.PatrolDestination, arrivalRadius, out Vector2 direction))
        {
            _locomotion.Walk(in context, direction * speed);
            return;
        }

        Vector2 chosen = _steering.NextWaypoint(in context, brain.HomePosition, brain.PatrolRadius);
        AiLocomotion.Stop(context.World, context.Entity);
        brain = brain with
        {
            PatrolDestination = chosen,
            PatrolWaitTicks = brain.Pause.TicksFor(context.TickIndex, context.Entity.Id)
        };
    }
}
