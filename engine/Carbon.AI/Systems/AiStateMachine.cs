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

    public AiStateMachine(
        IdleState idle,
        PatrolState patrol,
        ChaseState chase,
        AttackState attack,
        FleeState flee,
        ReturnHomeState returnHome,
        ArrivingState arriving)
    {
        _states[(int)AiState.Idle] = idle;
        _states[(int)AiState.Patrol] = patrol;
        _states[(int)AiState.Chase] = chase;
        _states[(int)AiState.Attack] = attack;
        _states[(int)AiState.Flee] = flee;
        _states[(int)AiState.ReturnHome] = returnHome;
        _states[(int)AiState.Arriving] = arriving;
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
