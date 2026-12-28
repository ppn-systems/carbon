// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Actors;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Replication;

/// <summary>Fills in what stands around a position: villagers, cave mouths and moored balloons. Call under the world lock.</summary>
internal sealed class WorldPopulation(
    VillagePopulation villages,
    GeneratedSiteStreamer sites,
    WorldPersistenceFlusher flusher,
    ChunkWorld2D chunkWorld,
    float tileSize)
{
    /// <summary>Grows the chunks around the spawn point and fills them.</summary>
    public void PopulateSpawn()
    {
        Vector2 spawn = chunkWorld.SpawnWorldPosition;
        chunkWorld.UpdateAroundPosition(spawn, chunkRadius: AuthoritativeWorld.StreamChunkRadius, evictionRadius: 8);
        this.PopulateAround(spawn);
    }

    public void PopulateAround(Vector2 worldPos)
    {
        villages.PopulateAround(worldPos, radius: 2);
        int centerChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.X / tileSize));
        int centerChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.Y / tileSize));
        _ = sites.EnsureAround(centerChunkX, centerChunkY, AuthoritativeWorld.StreamChunkRadius, flusher.DirtyChunks);
    }
}
