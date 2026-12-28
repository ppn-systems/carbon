// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Configuration;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Players;
using Carbon.Application.World.Props;
using Carbon.Application.World.Smelting;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy.Seasons;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Hosting;

/// <summary>Applies developer-only debug overrides and stages debug props, fields, and furnaces at boot (ADR-050, ADR-053).</summary>
internal sealed class WorldDebugStaging(
    Lock gate,
    float tileSize,
    int tickRate,
    ChunkWorld2D chunkWorld,
    IWorldGenerator generator,
    DebugArrival debugArrival,
    WorldTickClock clock,
    PropDebugScenes propScenes,
    WorldTables tables,
    FurnaceRebuild furnaceRebuild,
    FarmFields? fields,
    VillagerSpawner villagerSpawner,
    SharedWorldState shared)
{
    private readonly Lock _gate = gate;
    private readonly float _tileSize = tileSize;
    private readonly int _tickRate = tickRate;
    private readonly ChunkWorld2D _chunkWorld = chunkWorld;
    private readonly IWorldGenerator _generator = generator;
    private readonly DebugArrival _debugArrival = debugArrival;
    private readonly WorldTickClock _clock = clock;
    private readonly PropDebugScenes _propScenes = propScenes;
    private readonly WorldTables _tables = tables;
    private readonly FurnaceRebuild _furnaceRebuild = furnaceRebuild;
    private readonly FarmFields? _fields = fields;
    private readonly VillagerSpawner _villagerSpawner = villagerSpawner;
    private readonly SharedWorldState _shared = shared;

    /// <summary>Applies developer-only overrides and returns a one-line summary for the boot log.</summary>
    public string Apply(WorldDebugOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        if (!overrides.IsActive)
        {
            return "none";
        }

        lock (_gate)
        {
            (int spawnX, int spawnY) = _chunkWorld.SpawnTile;
            bool movesSpawn = false;
            if (_generator is ProceduralWorldGenerator procGen)
            {
                (spawnX, spawnY) = DebugSpawnResolver.Resolve(procGen, _chunkWorld.SpawnTile, overrides, out movesSpawn);
                if (movesSpawn)
                {
                    _debugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * _tileSize, (spawnY + 0.5f) * _tileSize);
                }
            }
            else if (overrides.SpawnTile is (int tileX, int tileY))
            {
                // A hand-crafted hub (Skyhaven, ADR-050) has no biomes or villages to search, but an exact tile still works.
                (spawnX, spawnY) = (tileX, tileY);
                movesSpawn = true;
                _debugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * _tileSize, (spawnY + 0.5f) * _tileSize);
            }

            _debugArrival.StartLevel = overrides.StartLevel ?? 0;
            _debugArrival.StartHour = overrides.StartHour;
            _debugArrival.StatusEffects = overrides.StatusEffects;
            if (overrides.StartHour is float hour)
            {
                // The clock is a pure function of the tick (WorldProgression), so the start hour is a tick offset.
                float hoursAhead = (((hour - WorldProgression.DefaultStartHour) % 24f) + 24f) % 24f;
                double seconds = hoursAhead / 24.0 * WorldProgression.DefaultDayLengthSeconds;
                _clock.WindTo((ulong)SimulationTicks.Nearest(seconds, _tickRate));
            }

            int staged = (overrides.UseTreeStages ? _propScenes.StageTreesAroundLocked(spawnX, spawnY) : 0) +
                (overrides.UsePlantedGrove ? _propScenes.PlantGroveLocked(spawnX, spawnY) : 0);
            if (overrides.LodeStage > 0)
            {
                _ = _propScenes.BreakLodeLocked(spawnX, spawnY, overrides.LodeStage);
            }

            if (overrides.UseFurnace)
            {
                this.PlaceDebugFurnaceLocked(spawnX, spawnY);
            }

            if (overrides.UseFarmField)
            {
                _fields?.Debug.Plant(spawnX, spawnY);
            }

            if (overrides.UseMeeting)
            {
                DebugMeeting.Stage(_villagerSpawner, spawnX, spawnY);
            }

            if (SeasonCodes.TryParse(overrides.Season, out SeasonKind forced))
            {
                _shared.SeasonSwitch.Force(forced);
            }

            string spawnText = movesSpawn ? $"{spawnX},{spawnY}" : "default";
            string hourText = overrides.StartHour?.ToString("0.##", CultureInfo.InvariantCulture) ?? "default";
            return $"spawn={spawnText}, startHour={hourText}, startLevel={overrides.StartLevel?.ToString(CultureInfo.InvariantCulture) ?? "default"}, treeStages={staged}";
        }
    }

    // Debug screenshots (CARBON_DEBUG_FURNACE, ADR-053): a furnace two tiles east of the spawn with copper ore, coal
    // and two finished ingots, burning from the first tick.
    private void PlaceDebugFurnaceLocked(int spawnX, int spawnY)
    {
        int x = spawnX + 2;
        int y = spawnY;
        _chunkWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
        ItemCatalog items = _tables.ItemRules.ItemCatalog;
        if (!_chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) || delta is null ||
            !items.TryGetByCode("copper_ore", out ItemCatalogEntry? ore) ||
            !items.TryGetByCode("coal", out ItemCatalogEntry? coal) ||
            !items.TryGetByCode("copper_ingot", out ItemCatalogEntry? ingot))
        {
            return;
        }

        FurnaceState loaded = new()
        {
            InputItemId = (ushort)ore.Id,
            InputCount = 12,
            FuelItemId = (ushort)coal.Id,
            FuelCount = 3,
            OutputItemId = (ushort)ingot.Id,
            OutputCount = 2,
        };
        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        _furnaceRebuild.RebuildLocked();
    }
}
