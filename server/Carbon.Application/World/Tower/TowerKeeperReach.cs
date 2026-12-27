// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Economy.Tower;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Tower;

/// <summary>Who stands next to a Tower Keeper and may be served. Call under the world lock.</summary>
internal sealed class TowerKeeperReach(LivingPlayers living, NpcReach people, WorldTables tables)
{
    /// <summary>Gets what the Keeper offers, or null where there is no tower and nobody is served.</summary>
    public TowerTable? Table => tables.Tower;

    /// <summary>Checks that the player is alive and next to the Tower Keeper.</summary>
    public TowerError ValidateLocked(ulong connectionId, ulong npcNetworkId, out PlayerState? state)
    {
        if (this.Table is null ||
            !living.TryGet(connectionId, out state, out _) ||
            !people.TryGetPerson(npcNetworkId, NpcCapabilities.Tower, out _) ||
            !people.TryGetBody(npcNetworkId, out Entity keeper))
        {
            state = null;
            return TowerError.InvalidRequest;
        }

        return people.IsBeside(state.Entity, keeper) ? TowerError.None : TowerError.OutOfRange;
    }
}
