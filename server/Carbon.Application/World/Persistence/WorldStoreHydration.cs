// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Farming;
using Carbon.Application.World.Persistence.WorldState;
using Carbon.Application.World.Replication.Visibility;

namespace Carbon.Application.World.Persistence;

/// <summary>Hydrates persisted chunk deltas, trader sales, and farm plots into a world at boot.</summary>
internal sealed class WorldStoreHydration(
    ChunkDeltaStore chunkDeltaStore,
    Lock gate,
    TraderSalesLedger traderSales,
    FarmFields? fields,
    ChunkDeltaImport chunks,
    WorldPopulation population,
    RaidRecovery raidRecovery)
{
    /// <summary>Loads all chunk delta rows from storage and hydrates the world.</summary>
    public async Task InitializeAsync(CancellationToken ct = default) =>
        await this.InitializeAsync(await chunkDeltaStore.LoadAllAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>Hydrates the world from chunk delta rows already read.</summary>
    public async Task InitializeAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(deltas);

        IReadOnlyList<TraderStockRecord> sales = await traderSales.ReadAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FarmPlotRecord> plots = fields is null ? [] : await fields.Import.ReadAsync(chunks.WorldId, ct).ConfigureAwait(false);
        lock (gate)
        {
            traderSales.ImportLocked(sales);
            chunks.ImportLocked(deltas);
            population.PopulateAround(chunks.GrowSpawnLocked());

            // ADR-096 D8: a restart cancels battles; what broke is built again before the furnaces are counted.
            List<(int X, int Y)> rebuilt = raidRecovery.CancelSavedLocked();
            fields?.Import.Import(plots, rebuilt);
            chunks.RebuildLocked();

            // Last: who is watered takes the plots, the sprinklers built again and the rights, which WorldLoader loaded before this.
            fields?.Import.RestoreSprinklers();
        }
    }
}
