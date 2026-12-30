// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.Simulation.Networking;

namespace Carbon.AI.States;

/// <summary>
/// <see cref="AiState.Arriving"/> (ADR-134): the newcomer stands where it was born until its arrival has run out, then
/// takes up its state. The end is marked for replication, as clients are told who is arriving.
/// </summary>
internal sealed class ArrivingState : IAiState
{
    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        AiLocomotion.Stop(context.World, context.Entity);
        uint elapsed = Math.Min(context.ElapsedTicks, brain.ArrivalTicks);
        brain = brain with { ArrivalTicks = brain.ArrivalTicks - elapsed };
        if (brain.ArrivalTicks == 0)
        {
            brain = brain.Arrived();
            context.World.MarkDirty(context.Entity, EntityDirtyMask.Custom);
        }
    }
}
