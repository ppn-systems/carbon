// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.World;
using Carbon.Application.Data.Tables.World;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Farm plots over <c>Nalix.Database</c> (table <c>farm_plots</c>, ADR-103).</summary>
public sealed class FarmPlotStore
{
    private readonly CarbonDatabase _database;

    internal FarmPlotStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all farm plots belonging to <paramref name="worldId"/>.</summary>
    public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<FarmPlotRecord>>(_database.Read(worldId, static (snap, id) =>
        {
            List<FarmPlotRecord> list = [];
            foreach (FarmPlot row in snap.QueryIndex<ulong, FarmPlot, string>(FarmPlot.IndexByWorldId, id))
            {
                list.Add(new FarmPlotRecord(
                    row.WorldId,
                    row.TileX,
                    row.TileY,
                    row.OwnerId,
                    row.Crop,
                    row.PlantedAt,
                    row.GrownSeconds,
                    row.SettledAt,
                    row.WateredUntil));
            }

            return list;
        }));
    }
}
