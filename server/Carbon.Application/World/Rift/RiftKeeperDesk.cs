// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Rift;

/// <summary>What the offers ask of the world a Rift Keeper stands in: who may talk to the Keeper and who may be moved.</summary>
internal sealed class RiftKeeperDesk(Lock gate, PlayerRegistry players, LivingPlayers living, NpcReach people, BagLocks bags)
{
    /// <summary>Checks that the player is alive and next to the Rift Keeper of this world.</summary>
    public RiftError ValidateRiftKeeper(ulong connectionId, ulong npcNetworkId)
    {
        lock (gate)
        {
            if (!living.TryGet(connectionId, out PlayerState? state, out _) ||
                !people.TryGetPerson(npcNetworkId, NpcCapabilities.Rift, out _) ||
                !people.TryGetBody(npcNetworkId, out Entity keeper))
            {
                return RiftError.InvalidRequest;
            }

            return people.IsBeside(state.Entity, keeper) ? RiftError.None : RiftError.OutOfRange;
        }
    }

    /// <summary>Gets the connection the character plays on here, or 0.</summary>
    public ulong ConnectionOfRiftPlayer(Guid characterId)
    {
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> player in players)
            {
                if (player.Value.SourceCharacter.Id == characterId)
                {
                    return player.Key;
                }
            }

            return 0UL;
        }
    }

    /// <summary>Who plays on a connection here, and whether they may be moved now.</summary>
    public bool TryReadRiftPlayer(ulong connectionId, out Guid characterId, out string name, out bool ready)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                (characterId, name, ready) = (Guid.Empty, string.Empty, false);
                return false;
            }

            characterId = state.SourceCharacter.Id;
            name = state.SourceCharacter.Name;
            ready = !state.IsDead && state.Bout is null && !bags.IsBagLocked(connectionId);
            return true;
        }
    }
}
