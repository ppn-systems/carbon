// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Threat;

namespace Carbon.AI.States;

/// <summary>What an actor with nobody to fight does first: it looks for someone, and a marcher walks on.</summary>
internal sealed class Lookout
{
    private readonly AiTargetSelector _targets;
    private readonly AiLocomotion _locomotion;

    public Lookout(AiTargetSelector targets, AiLocomotion locomotion)
    {
        _targets = targets;
        _locomotion = locomotion;
    }

    /// <summary>Returns whether the tick is spent: the actor found someone or marched.</summary>
    public bool TryAct(in AiStepContext context, ref AiBrainComponent brain)
    {
        Carbon.Simulation.ECS.Entity target = _targets.SelectTarget(in context, in brain);
        if (target.IsValid)
        {
            brain = brain.Chasing(target);

            // Social aggro: the pack joins the pull (alerted allies do not re-broadcast).
            _ = HelpCall.ToPack(context.World, context.Entity, context.Position, target, 1f, context.AggroMultiplier, context.AggroScratch);
            return true;
        }

        if (!brain.Marches)
        {
            return false;
        }

        // Base defence (ADR-096 D2): with nobody to fight, walk on to the guard post at HomePosition. A blocked marcher
        // keeps pushing at whatever is in the way; the server breaks the plot's structures for it. A marcher ignores the
        // speed of the ground on purpose: a battle keeps its time.
        Vector2 toPost = brain.HomePosition - context.Position;
        float distanceSquared = toPost.LengthSquared();
        Vector2 march = distanceSquared > 256f ? toPost / MathF.Sqrt(distanceSquared) : Vector2.Zero;
        _locomotion.Walk(in context, march * (brain.MoveSpeed * context.StatusSpeedScale));
        return true;
    }
}
