// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.AI.Steering;

namespace Carbon.AI.States;

/// <summary><see cref="AiState.Idle"/>: stands and looks out.</summary>
internal sealed class IdleState : IAiState
{
    private readonly Lookout _lookout;

    public IdleState(Lookout lookout) => _lookout = lookout;

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        if (!_lookout.TryAct(in context, ref brain))
        {
            AiLocomotion.Stop(context.World, context.Entity);
        }
    }
}
