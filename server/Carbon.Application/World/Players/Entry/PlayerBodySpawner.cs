// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures;
using Carbon.Creatures.Components;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Entry;

/// <summary>Gives an entering player a body in the world, on ground that is loaded and lived in. Under the world lock.</summary>
internal sealed class PlayerBodySpawner(
    ChunkWorld2D chunkWorld,
    IGroundPopulation population,
    NetworkIds ids,
    WorldSimulation simulation,
    WorldTraits traits,
    CreatureSystems creatures)
{
    /// <summary>Spawns the entity of the connection at <paramref name="position"/>.</summary>
    public Entity Spawn(ulong connectionId, Vector2 position, out ulong networkId)
    {
        chunkWorld.UpdateAroundPosition(position, chunkRadius: WorldDefaults.StreamChunkRadius, evictionRadius: 8, stream: connectionId);
        population.PopulateAround(position);

        networkId = ids.Next();
        Entity entity = simulation.SpawnNetworkEntity(networkId, position, WorldDefaults.DefaultEntityRadius);
        // Players swim and dive: deep water does not block them (ADR-032 D10); it still blocks land creatures.
        simulation.Entities.SetCollider(entity, SwimmingColliders.AsSwimmer(new Collider2D(
            ColliderKind.Circle, WorldDefaults.DefaultEntityRadius, false, WorldLayers.Player, uint.MaxValue)));
        simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
        simulation.Entities.SetComponent(entity, default(SpawnAnchorComponent));
        if (!traits.IsTown)
        {
            creatures.Spawner.RequestScan();
        }

        return entity;
    }
}
