// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Grounds;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Defence;

/// <summary>The monsters of the running raids, which live and leave with their battle. Call under the world lock.</summary>
internal sealed class RaidMonsters(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actors, DefenceGrounds grounds)
{
    /// <summary>Gets whether the monster belongs to a running raid.</summary>
    public bool IsBattleMonster(Entity entity)
    {
        foreach (DefenceBattle battle in grounds.Battles)
        {
            if (battle.Monsters.Contains(entity))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Forgets the dead of a battle.</summary>
    public void Prune(DefenceBattle battle)
    {
        for (int i = battle.Monsters.Count - 1; i >= 0; i--)
        {
            Entity monster = battle.Monsters[i];
            if (!simulation.Entities.IsAlive(monster) ||
                (simulation.Entities.HasHealth(monster) && simulation.Entities.GetHealth(monster).IsDead))
            {
                battle.Monsters.RemoveAt(i);
            }
        }
    }

    /// <summary>Takes the monsters of a battle that is over out of the world.</summary>
    public void Dismiss(DefenceBattle battle)
    {
        foreach (Entity monster in battle.Monsters)
        {
            if (!simulation.Entities.IsAlive(monster))
            {
                continue;
            }

            if (simulation.TryGetNetworkIdentity(monster, out NetworkIdentity identity))
            {
                _ = actors.Remove(identity.NetworkId);
            }

            simulation.DespawnEntity(monster);
        }

        battle.Monsters.Clear();
    }
}
