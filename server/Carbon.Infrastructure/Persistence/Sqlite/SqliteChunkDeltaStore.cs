// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// Pure SQLite store for serialized <c>ChunkDelta</c> records using prepared transactional batches.
/// </summary>
public sealed class SqliteChunkDeltaStore : IChunkDeltaStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SqliteChunkDeltaStore"/> class.
    /// </summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteChunkDeltaStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PersistedChunkDelta>> LoadAllAsync(CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.ChunkDeltaLoadAllSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);

        return await PersistenceStoreSql.ReadChunkDeltasAsync(cmd, isSqlite: true, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PersistedChunkDelta>> LoadAllForWorldAsync(string worldId, CancellationToken ct = default)
    {
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.ChunkDeltaLoadForWorldSql, conn);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = cmd.Parameters.AddWithValue("@world_id", worldId);

        return await PersistenceStoreSql.ReadChunkDeltasAsync(cmd, isSqlite: true, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<PersistedChunkDelta> deltas, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (deltas.Count == 0)
        {
            return;
        }

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);

        SqliteTransaction tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        SqliteCommand cmd = new(PersistenceStoreSql.ChunkDeltaUpsertSql, conn, tx);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);

        SqliteParameter pWorld = cmd.Parameters.Add("@world_id", SqliteType.Text);
        SqliteParameter pCx = cmd.Parameters.Add("@cx", SqliteType.Integer);
        SqliteParameter pCy = cmd.Parameters.Add("@cy", SqliteType.Integer);
        SqliteParameter pRev = cmd.Parameters.Add("@rev", SqliteType.Integer);
        SqliteParameter pVer = cmd.Parameters.Add("@ver", SqliteType.Integer);
        SqliteParameter pPayload = cmd.Parameters.Add("@payload", SqliteType.Blob);
        SqliteParameter pUpdated = cmd.Parameters.Add("@updated", SqliteType.Integer);
        await cmd.PrepareAsync(ct).ConfigureAwait(false);

        for (int i = 0; i < deltas.Count; i++)
        {
            PersistedChunkDelta d = deltas[i];
            pWorld.Value = d.WorldId;
            pCx.Value = d.ChunkX;
            pCy.Value = d.ChunkY;
            pRev.Value = (long)d.Revision;
            pVer.Value = (int)d.GeneratorVersion;
            pPayload.Value = d.Payload;
            pUpdated.Value = d.UpdatedAtUtc.ToUnixTimeMilliseconds();
            _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
