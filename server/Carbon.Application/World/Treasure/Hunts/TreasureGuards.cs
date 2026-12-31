// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players.Activities;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>
/// The living guards of every hunt. A guard belongs to its hunt alone: nobody else is paid for it, tames it or has it die
/// to the weather. Call under the world lock.
/// </summary>
internal sealed class TreasureGuards(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId)
{
    private readonly Dictionary<Entity, TreasureHunt> _guards = [];

    public void AddLocked(TreasureHunt hunt, Entity guard)
    {
        hunt.Guards.Add(guard);
        _guards[guard] = hunt;
    }

    /// <summary>Takes a guard that is gone off its hunt.</summary>
    public void RemoveLocked(TreasureHunt hunt, int index)
    {
        _ = _guards.Remove(hunt.Guards[index]);
        hunt.Guards.RemoveAt(index);
    }

    /// <summary>Sends the guards of a hunt off; the hunt stays.</summary>
    public void DespawnLocked(TreasureHunt hunt)
    {
        for (int i = 0; i < hunt.Guards.Count; i++)
        {
            _ = _guards.Remove(hunt.Guards[i]);
            if (simulation.Entities.IsAlive(hunt.Guards[i]))
            {
                simulation.DespawnEntity(hunt.Guards[i]);
            }
        }

        hunt.Guards.Clear();
        hunt.IsGuarded = false;
        hunt.AwaySinceTick = 0UL;
    }

    public bool IsGuardLocked(Entity entity) => _guards.ContainsKey(entity);

    public bool IsGuardLocked(ulong monsterNetworkId) =>
        _guards.Count > 0 && simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity entity) && _guards.ContainsKey(entity);

    /// <summary>Takes a killed guard out of the normal rewards. <see langword="false"/> for any other monster.</summary>
    public bool TryTakeKilledLocked(ulong monsterNetworkId)
    {
        if (_guards.Count == 0 ||
            !simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity entity) ||
            !_guards.Remove(entity, out TreasureHunt? hunt))
        {
            return false;
        }

        _ = hunt.Guards.Remove(entity);
        _ = actorsByNetworkId.Remove(monsterNetworkId);
        return true;
    }
}
