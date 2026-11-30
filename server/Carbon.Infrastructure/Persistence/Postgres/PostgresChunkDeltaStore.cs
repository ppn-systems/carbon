// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;
using NpgsqlTypes;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>
/// Pure <c>Npgsql</c> store persisting serialized <c>ChunkDelta</c> blobs in atomic batches.
/// </summary>
public sealed class PostgresChunkDeltaStore : IChunkDeltaStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresChunkDeltaStore"/> class.
    /// </summary>
    /// <param name="dataSource">PostgreSQL data source.</param>
    public PostgresChunkDeltaStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PersistedChunkDelta>> LoadAllAsync(CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.ChunkDeltaLoadAllSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);

        return await PersistenceStoreSql.ReadChunkDeltasAsync(cmd, isSqlite: false, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PersistedChunkDelta>> LoadAllForWorldAsync(string worldId, CancellationToken ct = default)
    {
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlCommand cmd = new(PersistenceStoreSql.ChunkDeltaLoadForWorldSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("world_id", worldId);

        return await PersistenceStoreSql.ReadChunkDeltasAsync(cmd, isSqlite: false, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<PersistedChunkDelta> deltas, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (deltas.Count == 0)
        {
            return;
        }

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        NpgsqlTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        NpgsqlBatch batch = new(conn, tx);
        await using ConfiguredAsyncDisposable batchScope = batch.ConfigureAwait(false);

        for (int i = 0; i < deltas.Count; i++)
        {
            PersistedChunkDelta d = deltas[i];
            NpgsqlBatchCommand item = new(PersistenceStoreSql.ChunkDeltaUpsertSql);
            _ = item.Parameters.Add(new NpgsqlParameter("world_id", NpgsqlDbType.Text) { Value = d.WorldId });
            _ = item.Parameters.Add(new NpgsqlParameter("cx", NpgsqlDbType.Integer) { Value = d.ChunkX });
            _ = item.Parameters.Add(new NpgsqlParameter("cy", NpgsqlDbType.Integer) { Value = d.ChunkY });
            _ = item.Parameters.Add(new NpgsqlParameter("rev", NpgsqlDbType.Bigint) { Value = (long)d.Revision });
            _ = item.Parameters.Add(new NpgsqlParameter("ver", NpgsqlDbType.Integer) { Value = (int)d.GeneratorVersion });
            _ = item.Parameters.Add(new NpgsqlParameter("payload", NpgsqlDbType.Bytea) { Value = d.Payload });
            _ = item.Parameters.Add(new NpgsqlParameter("updated", NpgsqlDbType.TimestampTz) { Value = d.UpdatedAtUtc });
            batch.BatchCommands.Add(item);
        }

        _ = await batch.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
