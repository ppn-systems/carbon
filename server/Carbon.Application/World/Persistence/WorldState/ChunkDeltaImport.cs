// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.World.Construction.Doors;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Maps.Streaming;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Persistence.WorldState;

/// <summary>Puts the stored chunk deltas of a world back at boot, and then what stands in them. Call under the world lock.</summary>
internal sealed class ChunkDeltaImport(
    string worldId,
    ChunkWorld2D chunkWorld,
    WorldTickClock clock,
    FurnaceRebuild furnaceRebuild,
    ChestContents chestContents,
    Doorways doorways,
    ILogger logger)
{
    /// <summary>Gets the world whose rows are read.</summary>
    public string WorldId => worldId;

    /// <summary>Imports this world's rows: one that cannot be read, or that another generator made, is left out.</summary>
    public void ImportLocked(IReadOnlyList<ChunkDeltaRecord> deltas)
    {
        int otherGenerator = 0;
        for (int i = 0; i < deltas.Count; i++)
        {
            if (!string.Equals(deltas[i].WorldId, worldId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ChunkDelta domainDelta;
            try
            {
                domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, clock.CurrentTick, chunkWorld.Generator.Structures);
            }
            catch (FormatException ex)
            {
                // An unreadable row is dropped, so the chunk comes back from its baseline (ADR-119). Boot never fails on a stored row.
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning(
                        "Dropped the stored delta of chunk ({ChunkX}, {ChunkY}): {Reason}",
                        deltas[i].ChunkX,
                        deltas[i].ChunkY,
                        ex.Message);
                }

                continue;
            }

            if (domainDelta.Buildings.LeftOutStructureCount > 0 && logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    "Left out {Count} stored structures of chunk ({ChunkX}, {ChunkY}): structures.json does not know their kind.",
                    domainDelta.Buildings.LeftOutStructureCount,
                    deltas[i].ChunkX,
                    deltas[i].ChunkY);
            }

            if (!chunkWorld.ImportDelta(domainDelta))
            {
                otherGenerator++;
            }
        }

        if (otherGenerator > 0 && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(
                "Skipped {Count} stored chunk deltas of world {WorldId}: another generator version made them, so those chunks grow from the seed.",
                otherGenerator,
                worldId);
        }
    }

    /// <summary>Grows the chunks around the spawn point, the imported deltas in them.</summary>
    /// <returns>The spawn point.</returns>
    public Vector2 GrowSpawnLocked()
    {
        Vector2 spawn = chunkWorld.SpawnWorldPosition;
        chunkWorld.UpdateAroundPosition(spawn, chunkRadius: WorldDefaults.StreamChunkRadius, evictionRadius: 8);
        return spawn;
    }

    /// <summary>Rebuilds what the imported buildings hold. Call when nothing builds on them any more.</summary>
    public void RebuildLocked()
    {
        // ADR-053: furnaces that were smelting when the world was saved carry on.
        furnaceRebuild.RebuildLocked();
        chestContents.RebuildLocked();
        doorways.CloseAutoOpenedLocked();
    }
}
