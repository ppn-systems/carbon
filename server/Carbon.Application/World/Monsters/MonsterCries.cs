// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Attacks;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>What attacks did besides hitting, cry by cry: summons, then the rally. Call under the world lock.</summary>
internal sealed class MonsterCries(WorldSimulation simulation, MonsterSummons summons, MonsterRallies rallies)
{
    /// <summary>Runs what attacks did besides hitting: summons and rallies.</summary>
    public void ProcessAttackUtilities()
    {
        ReadOnlySpan<AttackUtilityEvent> events = simulation.Events.Read<AttackUtilityEvent>();
        for (int i = 0; i < events.Length; i++)
        {
            AttackUtilityEvent cry = events[i];
            if (!simulation.Entities.IsAlive(cry.Attacker) || !simulation.Entities.HasTransform(cry.Attacker))
            {
                continue;
            }

            // AttackSystem.ExecutePhase already applied the authoritative self-heal once on Active tick 1;
            // the host processes only the companion minion summons here to prevent double healing.
            if (summons.Answer(in cry))
            {
                rallies.Rally(cry.Attacker);
            }
        }

        simulation.Events.Clear<AttackUtilityEvent>();
    }
}
