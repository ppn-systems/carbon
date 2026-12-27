// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Maps.Streaming;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Persistence;

/// <summary>Hydrates persisted chunk deltas, trader sales, and farm plots into a world at boot.</summary>
internal sealed class WorldStoreHydration(
    string worldId,
    Lock gate,
    IChunkDeltaStore chunkDeltaStore,
    TraderSalesLedger traderSales,
    FarmFields? fields,
    WorldTickClock clock,
    ChunkWorld2D chunkWorld,
    WorldPopulation population,
    RaidRecovery raidRecovery,
    FurnaceRebuild furnaceRebuild,
    ChestContents chestContents,
    Doorways doorways,
    ILogger logger,
    int streamChunkRadius)
{
    private readonly string _worldId = worldId;
    private readonly Lock _gate = gate;
    private readonly IChunkDeltaStore _chunkDeltaStore = chunkDeltaStore;
    private readonly TraderSalesLedger _traderSales = traderSales;
    private readonly FarmFields? _fields = fields;
    private readonly WorldTickClock _clock = clock;
    private readonly ChunkWorld2D _chunkWorld = chunkWorld;
    private readonly WorldPopulation _population = population;
    private readonly RaidRecovery _raidRecovery = raidRecovery;
    private readonly FurnaceRebuild _furnaceRebuild = furnaceRebuild;
    private readonly ChestContents _chestContents = chestContents;
    private readonly Doorways _doorways = doorways;
    private readonly ILogger _logger = logger;
    private readonly int _streamChunkRadius = streamChunkRadius;

    /// <summary>Loads all chunk delta rows from storage and hydrates the world.</summary>
    public async Task InitializeAsync(CancellationToken ct = default) =>
        await this.InitializeAsync(await _chunkDeltaStore.LoadAllAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>Hydrates the world from chunk delta rows already read.</summary>
    public async Task InitializeAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(deltas);

        IReadOnlyList<TraderStockRecord> sales = await _traderSales.ReadAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FarmPlotRecord> plots = _fields is null ? [] : await _fields.Import.ReadAsync(_worldId, ct).ConfigureAwait(false);
        lock (_gate)
        {
            _traderSales.ImportLocked(sales);
            int otherGenerator = 0;
            for (int i = 0; i < deltas.Count; i++)
            {
                if (!string.Equals(deltas[i].WorldId, _worldId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ChunkDelta domainDelta;
                try
                {
                    domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, _clock.CurrentTick, _chunkWorld.Generator.Structures);
                }
                catch (FormatException ex)
                {
                    // An unreadable row is dropped, so the chunk comes back from its baseline (ADR-119). Boot never fails on a stored row.
                    if (_logger.IsEnabled(LogLevel.Warning))
                    {
                        _logger.LogWarning(
                            "Dropped the stored delta of chunk ({ChunkX}, {ChunkY}): {Reason}",
                            deltas[i].ChunkX,
                            deltas[i].ChunkY,
                            ex.Message);
                    }

                    continue;
                }

                if (domainDelta.Buildings.LeftOutStructureCount > 0 && _logger.IsEnabled(LogLevel.Warning))
                {
                    _logger.LogWarning(
                        "Left out {Count} stored structures of chunk ({ChunkX}, {ChunkY}): structures.json does not know their kind.",
                        domainDelta.Buildings.LeftOutStructureCount,
                        deltas[i].ChunkX,
                        deltas[i].ChunkY);
                }

                if (!_chunkWorld.ImportDelta(domainDelta))
                {
                    otherGenerator++;
                }
            }

            if (otherGenerator > 0 && _logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning(
                    "Skipped {Count} stored chunk deltas of world {WorldId}: another generator version made them, so those chunks grow from the seed.",
                    otherGenerator,
                    _worldId);
            }

            Vector2 originSpawn = _chunkWorld.SpawnWorldPosition;
            _chunkWorld.UpdateAroundPosition(originSpawn, chunkRadius: _streamChunkRadius, evictionRadius: 8);
            _population.PopulateAround(originSpawn);

            // ADR-096 D8: a restart cancels battles; what broke is built again before the furnaces are counted.
            List<(int X, int Y)> rebuilt = _raidRecovery.CancelSavedLocked();
            _fields?.Import.Import(plots, rebuilt);

            // ADR-053: furnaces that were smelting when the world was saved carry on.
            _furnaceRebuild.RebuildLocked();
            _chestContents.RebuildLocked();
            _doorways.CloseAutoOpenedLocked();

            // Last: who is watered takes the plots, the sprinklers built again and the rights, which WorldLoader loaded before this.
            _fields?.Import.RestoreSprinklers();
        }
    }
}
