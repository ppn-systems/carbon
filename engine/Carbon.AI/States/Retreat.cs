// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Threat;

namespace Carbon.AI.States;

/// <summary>An actor gives up its fight of its own accord: it forgets everyone and turns for home.</summary>
internal static class Retreat
{
    public static void Begin(in AiStepContext context, ref AiBrainComponent brain)
    {
        EnemyLoss.ForgetAll(context.Entities, context.Entity);
        if (brain.State != AiState.Chase)
        {
            AiLocomotion.Stop(context.World, context.Entity);
        }

        brain = brain.GoingHome();
    }
}
