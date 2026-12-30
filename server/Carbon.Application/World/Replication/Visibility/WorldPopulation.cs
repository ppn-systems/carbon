// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Players.Ports;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>Fills in what stands around a position: villagers, cave mouths and moored balloons. Call under the world lock.</summary>
internal sealed class WorldPopulation(
    VillagePopulation villages,
    GeneratedSiteStreamer sites,
    DirtyChunks unsaved,
    float tileSize) : IGroundPopulation
{
    public void PopulateAround(Vector2 worldPos)
    {
        villages.PopulateAround(worldPos, radius: 2);
        (int centerChunkX, int centerChunkY) = TileSpace.ChunkOf(worldPos, tileSize);
        _ = sites.EnsureAround(centerChunkX, centerChunkY, WorldDefaults.StreamChunkRadius, unsaved.Keys);
    }
}
