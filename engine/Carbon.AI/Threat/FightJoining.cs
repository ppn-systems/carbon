// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Components;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Threat;

/// <summary>A called actor takes over the fight of the one who called it, however far its own aggro reaches.</summary>
public static class FightJoining
{
    /// <summary>Sends <paramref name="joiner"/> after <paramref name="quarry"/>; without one it does nothing.</summary>
    public static void Join(EntityRegistry entities, Entity joiner, Entity quarry)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (!quarry.IsValid)
        {
            return;
        }

        entities.GetAttachmentStore<ThreatTable>().GetOrAdd(joiner, static () => new ThreatTable()).AddThreat(quarry, 1f);
        ref AiBrainComponent brain = ref entities.GetComponent<AiBrainComponent>(joiner);
        brain = brain.Chasing(quarry);
    }
}
