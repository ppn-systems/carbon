// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Configuration;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Hosting;

/// <summary>The scenes a debug start stages around the spawn (ADR-053).</summary>
internal sealed class DebugScenery(
    ChunkWorld2D chunkWorld,
    PropDebugScenes propScenes,
    DebugFurnace furnace,
    FarmFields? fields,
    VillagerSpawner villagerSpawner)
{
    /// <summary>Stages what the overrides ask for. Call under the world lock.</summary>
    /// <returns>The number of trees staged.</returns>
    public int StageLocked(WorldDebugOverrides overrides, int spawnX, int spawnY)
    {
        int staged = (overrides.UseTreeStages ? propScenes.StageTreesAroundLocked(spawnX, spawnY) : 0) +
            (overrides.UsePlantedGrove ? propScenes.PlantGroveLocked(spawnX, spawnY) : 0);
        if (overrides.LodeStage > 0)
        {
            _ = propScenes.BreakLodeLocked(spawnX, spawnY, overrides.LodeStage);
        }

        if (overrides.UseFurnace)
        {
            furnace.PlaceLocked(spawnX, spawnY);
        }

        DebugBeds.Place(chunkWorld, spawnX, spawnY, overrides.Beds);

        if (overrides.UseFarmField)
        {
            fields?.Debug.Plant(spawnX, spawnY);
        }

        if (overrides.UseMeeting)
        {
            DebugMeeting.Stage(villagerSpawner, spawnX, spawnY);
        }

        return staged;
    }
}
