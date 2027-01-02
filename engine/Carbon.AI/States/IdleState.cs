// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.Simulation.Networking;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Idle"/>: stands and looks out. One that can hide does so when it finds nobody.</summary>
internal sealed class IdleState : IAiState
{
    private readonly Lookout _lookout;

    public IdleState(Lookout lookout) => _lookout = lookout;

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        if (!_lookout.TryAct(in context, ref brain))
        {
            AiLocomotion.Stop(context.World, context.Entity);
            // One of the lake never lies on dry ground: it walks back first.
            if (context.Tactics.LurksInLava && context.Terrain.BaseGrid?.IsLavaAt(context.Position) == false)
            {
                brain = brain.GoingHome();
            }
            else if (context.Tactics.EmergeTicks > 0 && !brain.Marches)
            {
                brain = brain.Hiding();
                context.World.MarkDirty(context.Entity, EntityDirtyMask.Custom);
            }
        }
    }
}
