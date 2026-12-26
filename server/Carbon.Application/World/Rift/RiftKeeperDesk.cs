// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift;

/// <summary>What the offers ask of the world a Rift Keeper stands in: who may talk to the Keeper and who may be moved.</summary>
internal sealed class RiftKeeperDesk(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    NpcCatalog npcs,
    BagLocks bags)
{
    /// <summary>Checks that the player is alive and next to the Rift Keeper of this world.</summary>
    public RiftError ValidateRiftKeeper(ulong connectionId, ulong npcNetworkId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.HasTransform(state.Entity) ||
                !actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) ||
                npc.Kind != EntityKind.Npc ||
                (npcs.GetSpec(npc.ArchetypeId).Capabilities & NpcCapabilities.Rift) == 0 ||
                !simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity keeper) ||
                !simulation.Entities.HasTransform(keeper))
            {
                return RiftError.InvalidRequest;
            }

            float distance = Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetTransform(keeper).Position);
            return distance > EconomyService.VendorRangeSq ? RiftError.OutOfRange : RiftError.None;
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
