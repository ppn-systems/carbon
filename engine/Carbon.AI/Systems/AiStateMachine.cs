// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Components;
using Carbon.AI.States;
using Carbon.AI.Steering;

namespace Carbon.AI.Systems;

/// <summary>Gives an actor the step of the <see cref="AiState"/> it is in.</summary>
internal sealed class AiStateMachine
{
    private readonly IAiState[] _states = new IAiState[Enum.GetValues<AiState>().Length];

    /// <param name="states">Every state an actor can be in, each with its step.</param>
    public AiStateMachine(ReadOnlySpan<(AiState State, IAiState Step)> states)
    {
        foreach ((AiState state, IAiState step) in states)
        {
            _states[(int)state] = step;
        }
    }

    public void Step(in AiStepContext context, ref AiBrainComponent brain)
    {
        if (brain.RepathCooldownTicks > 0)
        {
            brain = brain with { RepathCooldownTicks = brain.RepathCooldownTicks - Math.Min(context.ElapsedTicks, brain.RepathCooldownTicks) };
        }

        _states[(int)brain.State].Step(in context, ref brain);
    }
}
