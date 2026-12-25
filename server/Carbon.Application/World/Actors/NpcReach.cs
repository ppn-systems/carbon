// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actors;

/// <summary>Whether an NPC that offers something stands near a point. Called only under the world lock.</summary>
internal sealed class NpcReach
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly uint _npcLayer;

    /// <summary>Initializes a new instance of the <see cref="NpcReach"/> class.</summary>
    public NpcReach(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, NpcCatalog npcs, uint npcLayer)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _npcLayer = npcLayer;
    }

    /// <summary>Gets whether a guard, shrine or forge keeper stands within the squared radius.</summary>
    public bool HasFriendlyNpcNear(Vector2 worldPos, float radiusSq) =>
        this.HasCapableNpcNear(worldPos, radiusSq, NpcCapabilities.TownGuard | NpcCapabilities.Shrine | NpcCapabilities.ForgeArtisan);

    /// <summary>Gets whether an NPC with any of the capabilities stands within the squared radius.</summary>
    public bool HasCapableNpcNear(Vector2 worldPos, float radiusSq, NpcCapabilities requiredCapabilities)
    {
        if (radiusSq < 0f)
        {
            return false;
        }

        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.Overlaps.Circle(worldPos, MathF.Sqrt(radiusSq), nearby, out int count, _npcLayer);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Entity npcEntity = nearby[i];
                if (!_simulation.TryGetNetworkIdentity(npcEntity, out NetworkIdentity id) ||
                    !_actorsByNetworkId.TryGetValue(id.NetworkId, out NpcActorProfile meta) ||
                    meta.Kind != EntityKind.Npc)
                {
                    continue;
                }

                NpcCapabilities caps = _npcs.GetSpec(meta.ArchetypeId).Capabilities;
                if ((caps & requiredCapabilities) == 0)
                {
                    continue;
                }

                if (Vector2.DistanceSquared(worldPos, _simulation.Entities.GetTransform(npcEntity).Position) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kv in _actorsByNetworkId)
        {
            if (kv.Value.Kind != EntityKind.Npc)
            {
                continue;
            }

            NpcCapabilities caps = _npcs.GetSpec(kv.Value.ArchetypeId).Capabilities;
            if ((caps & requiredCapabilities) == 0)
            {
                continue;
            }

            if (_simulation.TryGetEntityByNetworkId(kv.Key, out Entity npcEntity) &&
                _simulation.Entities.HasTransform(npcEntity) &&
                Vector2.DistanceSquared(worldPos, _simulation.Entities.GetTransform(npcEntity).Position) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether an auctioneer is within talking reach.</summary>
    public bool IsNearAuctioneer(Vector2 position)
    {
        foreach (KeyValuePair<ulong, NpcActorProfile> actor in _actorsByNetworkId)
        {
            if (actor.Value.Kind == EntityKind.Npc && (_npcs.GetSpec(actor.Value.ArchetypeId).Capabilities & NpcCapabilities.Auction) != 0 &&
                _simulation.TryGetEntityByNetworkId(actor.Key, out Entity npc) && _simulation.Entities.HasTransform(npc) &&
                Vector2.DistanceSquared(position, _simulation.Entities.GetTransform(npc).Position) <= StationReach.NpcPx * StationReach.NpcPx)
            {
                return true;
            }
        }

        return false;
    }
}
