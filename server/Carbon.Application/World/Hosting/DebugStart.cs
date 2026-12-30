// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Configuration;
using Carbon.Application.World.Admin.Navigation;
using Carbon.Application.World.Players.Entry;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Hosting;

/// <summary>Where and how a debug start arrives (ADR-050): the spawn, the level, the statuses and the hour.</summary>
internal sealed class DebugStart(
    float tileSize,
    ChunkWorld2D chunkWorld,
    IWorldGenerator generator,
    DebugArrival debugArrival,
    Action<float> setHour)
{
    /// <summary>Sets what arrivals get. Call under the world lock.</summary>
    /// <returns>The tile the debug scenes stand around, and whether the spawn moved there.</returns>
    public (int X, int Y, bool MovesSpawn) ApplyLocked(WorldDebugOverrides overrides)
    {
        (int spawnX, int spawnY) = chunkWorld.SpawnTile;
        bool movesSpawn = false;
        if (generator is ProceduralWorldGenerator procGen)
        {
            (spawnX, spawnY) = DebugSpawnResolver.Resolve(procGen, chunkWorld.SpawnTile, overrides, out movesSpawn);
            if (movesSpawn)
            {
                debugArrival.SpawnPosition = TileSpace.Middle(spawnX, spawnY, tileSize);
            }
        }
        else if (overrides.SpawnTile is (int tileX, int tileY))
        {
            // A hand-crafted hub (Skyhaven, ADR-050) has no biomes or villages to search, but an exact tile still works.
            (spawnX, spawnY) = (tileX, tileY);
            movesSpawn = true;
            debugArrival.SpawnPosition = TileSpace.Middle(spawnX, spawnY, tileSize);
        }

        debugArrival.StartLevel = overrides.StartLevel ?? 0;
        debugArrival.StatusEffects = overrides.StatusEffects;
        if (overrides.StartHour is float hour)
        {
            setHour(hour);
        }

        return (spawnX, spawnY, movesSpawn);
    }
}
