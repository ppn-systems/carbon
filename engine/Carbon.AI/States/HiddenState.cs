// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;

namespace Carbon.AI.States;

/// <summary>
/// <see cref="AiState.Hidden"/> (ADR-227 D10): lies still until someone comes within its aggro radius or strikes it, then
/// shows itself and goes after that one. The moment it begins to show itself is marked for replication, as that is when
/// clients are told.
/// </summary>
internal sealed class HiddenState : IAiState
{
    private readonly AiTargetSelector _targets;

    public HiddenState(AiTargetSelector targets) => _targets = targets;

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        AiLocomotion.Stop(context.World, context.Entity);
        if (brain.ArrivalTicks > 0)
        {
            uint left = brain.ArrivalTicks - Math.Min(context.ElapsedTicks, brain.ArrivalTicks);
            brain = left == 0 ? brain.Emerged() : brain with { ArrivalTicks = left };
            return;
        }

        Entity target = AiTargetSelector.IsValidLivingTarget(context.Entities, brain.TargetEntity)
            ? brain.TargetEntity
            : _targets.SelectTarget(in context, in brain);
        if (target.IsValid)
        {
            brain = brain.Emerging(target, context.Tactics.EmergeTicks);
            context.World.MarkDirty(context.Entity, EntityDirtyMask.Custom);
        }
    }
}
