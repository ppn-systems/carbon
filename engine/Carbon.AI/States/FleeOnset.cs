// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.AI.Components;
using Carbon.AI.Steering;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.AI.States;

/// <summary>When a wounded fighter breaks off, once in an engagement, and calls its pack to it.</summary>
internal sealed class FleeOnset
{
    private readonly IAiBody _body;

    public FleeOnset(IAiBody body) => _body = body;

    public bool TryBegin(in AiStepContext context, ref AiBrainComponent brain)
    {
        ref readonly AiTacticsComponent tactics = ref context.Tactics;
        EntityRegistry entities = context.Entities;
        if (brain.HasFled || tactics.FleeHealthFraction <= 0f || tactics.FleeTicks == 0 || !entities.HasHealth(context.Entity))
        {
            return false;
        }

        HealthComponent health = entities.GetHealth(context.Entity);
        if (health.IsDead || health.Max <= 0f || health.Current > health.Max * tactics.FleeHealthFraction)
        {
            return false;
        }

        brain = brain.Fleeing(tactics.FleeTicks);

        // A wounded pack member screams for help; allies weigh its attacker heavily.
        _ = HelpCall.ToPack(
            context.World,
            context.Entity,
            context.Position,
            brain.TargetEntity,
            health.Max * 0.5f,
            context.AggroMultiplier,
            context.AggroScratch);
        _body.StartFleeing(context.World, context.Entity);
        return true;
    }
}
