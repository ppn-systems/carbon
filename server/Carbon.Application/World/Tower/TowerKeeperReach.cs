// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Economy.Tower;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Tower;

/// <summary>Who stands next to a Tower Keeper and may be served. Call under the world lock.</summary>
internal sealed class TowerKeeperReach(
    PlayerRegistry players,
    WorldSimulation simulation,
    Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
    NpcCatalog npcs,
    WorldTables tables)
{
    /// <summary>Gets what the Keeper offers, or null where there is no tower and nobody is served.</summary>
    public TowerTable? Table => tables.Economy?.Tower;

    /// <summary>Checks that the player is alive and next to the Tower Keeper.</summary>
    public TowerError ValidateLocked(ulong connectionId, ulong npcNetworkId, out PlayerState? state)
    {
        if (this.Table is null ||
            !players.TryGetByConnection(connectionId, out state) ||
            state.IsDead ||
            !simulation.Entities.HasTransform(state.Entity) ||
            !actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) ||
            npc.Kind != EntityKind.Npc ||
            (npcs.GetSpec(npc.ArchetypeId).Capabilities & NpcCapabilities.Tower) == 0 ||
            !simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity entity) ||
            !simulation.Entities.HasTransform(entity))
        {
            state = null;
            return TowerError.InvalidRequest;
        }

        float distance = Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, simulation.Entities.GetTransform(entity).Position);
        return distance > EconomyService.VendorRangeSq ? TowerError.OutOfRange : TowerError.None;
    }
}
