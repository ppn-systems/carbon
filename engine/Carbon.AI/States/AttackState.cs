// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Systems;
using Carbon.Simulation.ECS;

namespace Carbon.AI.States;

/// <summary>
/// <see cref="AiState.Attack"/>: stays while the target is in reach and in sight. The strike itself belongs to the attack
/// system, and a wind-up that is under way holds the actor until it lands.
/// </summary>
internal sealed class AttackState : IAiState
{
    /// <summary>How far past its reach a target may step before an attacking actor chases it again.</summary>
    private const float DisengageRangeFactor = 1.18f;

    private readonly AiTargetSelector _targets;
    private readonly AiNavigationSteerer _steerer;
    private readonly FleeOnset _flee;

    public AttackState(AiTargetSelector targets, AiNavigationSteerer steerer, FleeOnset flee)
    {
        _targets = targets;
        _steerer = steerer;
        _flee = flee;
    }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        Entity threat = _targets.SelectThreatTarget(in context, brain.TargetEntity);
        if (threat.IsValid && threat != brain.TargetEntity)
        {
            brain = brain.Chasing(threat);
            return;
        }

        Vector2 position = context.Position;
        if (!AiTargetSelector.IsValidLivingTarget(context.Entities, brain.TargetEntity) ||
            Vector2.DistanceSquared(position, brain.HomePosition) > context.LeashRadiusSquared)
        {
            Retreat.Begin(in context, ref brain);
            return;
        }

        if (_flee.TryBegin(in context, ref brain) || context.IsWindingUp)
        {
            return;
        }

        Vector2 targetPosition = context.Entities.GetTransform(brain.TargetEntity).Position;
        float disengageRange = brain.AttackRange * DisengageRangeFactor;
        if (Vector2.DistanceSquared(position, targetPosition) > disengageRange * disengageRange ||
            !_steerer.HasLineOfSight(context.World, in context.Terrain, position, targetPosition))
        {
            brain = brain.Chasing(brain.TargetEntity);
        }
    }
}
