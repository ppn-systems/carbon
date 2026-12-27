// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using Carbon.Creatures.Scaling;

namespace Carbon.Application.World.Combat;

/// <summary>Server-only champion affixes on a monster's hit: life steal heals the monster. Call under the world lock.</summary>
internal sealed class LifeSteal(WorldSimulation simulation, CreatureSystems creatures)
{
    /// <summary>Heals <paramref name="attacker"/>, when it is still there, by its affixes' share of <paramref name="dealt"/>.</summary>
    public void HealLocked(Entity attacker, byte affixMask, float dealt)
    {
        if (affixMask == 0 || dealt <= 0f || !simulation.Entities.IsAlive(attacker) || !simulation.Entities.HasHealth(attacker))
        {
            return;
        }

        IReadOnlyList<MonsterAffixConfig> affixes = creatures.Spawner.Ranks.Affixes;
        for (int i = 0; i < affixes.Count; i++)
        {
            if ((affixMask & (1 << i)) == 0 || affixes[i].LifeStealFraction <= 0f)
            {
                continue;
            }

            HealthComponent hp = simulation.Entities.GetHealth(attacker);
            if (!hp.IsDead && hp.Current < hp.Max)
            {
                simulation.Entities.SetHealth(attacker, new HealthComponent(MathF.Min(hp.Max, hp.Current + (dealt * affixes[i].LifeStealFraction)), hp.Max));
                simulation.MarkDirty(attacker, EntityDirtyMask.Health);
            }
        }
    }
}
