// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Trader sales per restock epoch over <c>Nalix.Database</c> (table <c>trader_stock</c>, ADR-025).</summary>
public sealed class TraderStockStore
{
    private readonly CarbonDatabase _database;

    internal TraderStockStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all saved trader stock entries.</summary>
    public Task<IReadOnlyList<TraderStockRecord>> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<TraderStockRecord>>(_database.Read(static snap =>
        {
            List<TraderStockRecord> rows = [];
            foreach (TraderStock row in snap.Scan<long, TraderStock>())
            {
                rows.Add(new TraderStockRecord(row.TraderKey, row.Epoch, row.Sold));
            }

            return rows;
        }));
    }

    /// <summary>Upserts a batch of trader stock records in one transaction.</summary>
    public Task SaveBatchAsync(List<TraderStockRecord> sales, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sales);
        if (sales.Count == 0)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync("trader_stock", "UPSERT", sales, static (tx, items) =>
        {
            TableSet<long, TraderStock> table = tx.Table<long, TraderStock>();
            for (int i = 0; i < items.Count; i++)
            {
                TraderStockRecord s = items[i];
                table.Upsert(new TraderStock
                {
                    TraderKey = s.TraderKey,
                    Epoch = s.Epoch,
                    Sold = s.Sold,
                });
            }
        }, ct);
    }
}
