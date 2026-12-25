// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Actors;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Replication;

/// <summary>Fills in what stands around a position: villagers and cave mouths. Call under the world lock.</summary>
internal sealed class WorldPopulation(
    SettlementNpcSpawner settlements,
    CavePortalStreamer cavePortals,
    WorldPersistenceFlusher flusher,
    float tileSize)
{
    public void PopulateAround(Vector2 worldPos)
    {
        settlements.PopulateAround(worldPos, radius: 2);
        int centerChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.X / tileSize));
        int centerChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(worldPos.Y / tileSize));
        _ = cavePortals.EnsureAroundChunkRadius(centerChunkX, centerChunkY, AuthoritativeWorld.StreamChunkRadius, flusher.DirtyChunks);
    }
}
