// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Puts to rest the villagers whose chunk is not loaded, and wakes the others. A village is populated once and its
/// people stay, so without this each one ever visited would walk ground that is generated anew for every step.
/// Called only under the world lock.
/// </summary>
internal sealed class VillagerRest
{
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly List<Entity> _villagers = new();

    public VillagerRest(WorldSimulation simulation, ChunkWorld2D chunkWorld, float tileSize)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _tileSize = tileSize;
    }

    /// <summary>Takes a villager into care.</summary>
    public void Add(Entity villager) => _villagers.Add(villager);

    /// <summary>Rests and wakes by what is loaded now.</summary>
    public void RestUnloaded()
    {
        EntityRegistry entities = _simulation.Entities;
        for (int i = _villagers.Count - 1; i >= 0; i--)
        {
            Entity villager = _villagers[i];
            if (!entities.IsAlive(villager) || !entities.HasTransform(villager))
            {
                _villagers.RemoveAt(i);
                continue;
            }

            Vector2 position = entities.GetTransform(villager).Position;
            bool loaded = _chunkWorld.Chunks.TryGet(
                Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / _tileSize)),
                Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / _tileSize)),
                out _);
            if (loaded == !entities.HasComponent<Dormant>(villager))
            {
                continue;
            }

            if (loaded)
            {
                _ = entities.RemoveComponent<Dormant>(villager);
                continue;
            }

            entities.SetComponent(villager, default(Dormant));
            if (entities.HasVelocity(villager) && entities.GetVelocity(villager).Linear != Vector2.Zero)
            {
                entities.GetVelocity(villager).Linear = Vector2.Zero;
                _simulation.MarkDirty(villager, EntityDirtyMask.Velocity);
            }
        }
    }
}
