// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Trader sales per restock epoch in SQL (table <c>trader_stock</c>, ADR-025).</summary>
public sealed class SqlTraderStockStore : ITraderStockStore
{
    private const string LoadAllSql = "SELECT trader_key, epoch, sold FROM trader_stock;";

    private const string UpsertSql = """
        INSERT INTO trader_stock (trader_key, epoch, sold, updated_at_ms)
        VALUES (@key, @epoch, @sold, @updated)
        ON CONFLICT (trader_key) DO UPDATE
        SET epoch = excluded.epoch, sold = excluded.sold, updated_at_ms = excluded.updated_at_ms;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlTraderStockStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlTraderStockStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<TraderStockRecord>> LoadAllAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadAllSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);

        List<TraderStockRecord> results = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] sold = await reader.GetFieldValueAsync<byte[]>(2, ct).ConfigureAwait(false);
            results.Add(new TraderStockRecord(reader.GetInt64(0), reader.GetInt64(1), sold));
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<TraderStockRecord> sales, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(sales);
        if (sales.Count == 0)
        {
            return;
        }

        object now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        (string Name, object Value)[][] rows = new (string, object)[sales.Count][];
        for (int i = 0; i < sales.Count; i++)
        {
            rows[i] = [("@key", sales[i].TraderKey), ("@epoch", sales[i].Epoch), ("@sold", sales[i].Sold), ("@updated", now)];
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, UpsertSql, rows, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
