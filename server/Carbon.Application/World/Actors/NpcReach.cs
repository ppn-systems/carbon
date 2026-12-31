// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actors;

/// <summary>The people of the world a player walks up to: who they are and who stands beside them. Called only under the world lock.</summary>
internal sealed class NpcReach
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly NpcCatalog _npcs;
    private readonly uint _npcLayer;
    private readonly HandRule _hand;

    /// <summary>Initializes a new instance of the <see cref="NpcReach"/> class.</summary>
    public NpcReach(
        WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, NpcCatalog npcs, uint npcLayer, HandRule hand)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _npcs = npcs;
        _npcLayer = npcLayer;
        _hand = hand;
    }

    /// <summary>Gets the NPC with that network id.</summary>
    public bool TryGetPerson(ulong networkId, out NpcActorProfile person) =>
        _actorsByNetworkId.TryGetValue(networkId, out person) && person.Kind == EntityKind.Npc;

    /// <summary>Gets the NPC with that network id who offers <paramref name="capability"/>.</summary>
    public bool TryGetPerson(ulong networkId, NpcCapabilities capability, out NpcActorProfile person) =>
        this.TryGetPerson(networkId, out person) && (_npcs.GetSpec(person.ArchetypeId).Capabilities & capability) != 0;

    /// <summary>Gets the body of that person, when they have a place in the world.</summary>
    public bool TryGetBody(ulong networkId, out Entity body) =>
        _simulation.TryGetEntityByNetworkId(networkId, out body) && _simulation.Entities.HasTransform(body);

    /// <summary>Gets whether <paramref name="player"/> stands within talking reach of <paramref name="body"/>.</summary>
    public bool IsBeside(Entity player, Entity body) =>
        _simulation.Entities.HasTransform(player) && _simulation.Entities.HasTransform(body) &&
        this.IsWithinReach(_simulation.Entities.GetTransform(player).Position, body);

    /// <summary>Gets whether a hand at the position reaches, within the radius, an NPC with any of the capabilities.</summary>
    public bool HasCapableNpcNear(Vector2 worldPos, float radius, NpcCapabilities requiredCapabilities)
    {
        if (radius < 0f)
        {
            return false;
        }

        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.Overlaps.Circle(worldPos, radius, nearby, out int count, _npcLayer);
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

                if (_hand.ReachesPoint(worldPos, _simulation.Entities.GetTransform(npcEntity).Position, radius))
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
                _hand.ReachesPoint(worldPos, _simulation.Entities.GetTransform(npcEntity).Position, radius))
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
                this.TryGetBody(actor.Key, out Entity npc) && this.IsWithinReach(position, npc))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsWithinReach(Vector2 position, Entity body) =>
        _hand.ReachesPoint(position, _simulation.Entities.GetTransform(body).Position, InteractionReach.TalkPx);
}
