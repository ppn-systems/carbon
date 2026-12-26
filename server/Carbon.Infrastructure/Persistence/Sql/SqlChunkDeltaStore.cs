// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>Serialized <c>ChunkDelta</c> records in SQL (table <c>world_chunk_deltas</c>).</summary>
public sealed class SqlChunkDeltaStore : IChunkDeltaStore
{
    private const string LoadAllSql = """
        SELECT chunk_x, chunk_y, revision, generator_version, payload, updated_at_ms, world_id
        FROM world_chunk_deltas;
        """;

    internal const string UpsertSql = """
        INSERT INTO world_chunk_deltas (world_id, chunk_x, chunk_y, revision, generator_version, payload, updated_at_ms)
        VALUES (@world_id, @cx, @cy, @rev, @ver, @payload, @updated)
        ON CONFLICT (world_id, chunk_x, chunk_y) DO UPDATE
        SET revision = excluded.revision,
            generator_version = excluded.generator_version,
            payload = excluded.payload,
            updated_at_ms = excluded.updated_at_ms;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlChunkDeltaStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlChunkDeltaStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(CancellationToken ct = default)
    {
        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, LoadAllSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);

        List<ChunkDeltaRecord> results = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            byte[] payload = await reader.GetFieldValueAsync<byte[]>(4, ct).ConfigureAwait(false);
            results.Add(new ChunkDeltaRecord(
                reader.GetInt32(0),
                reader.GetInt32(1),
                (uint)reader.GetInt64(2),
                (ushort)reader.GetInt32(3),
                payload,
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)),
                reader.GetString(6)));
        }

        return results;
    }

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (deltas.Count == 0)
        {
            return;
        }

        (string Name, object Value)[][] rows = new (string, object)[deltas.Count][];
        for (int i = 0; i < deltas.Count; i++)
        {
            ChunkDeltaRecord d = deltas[i];
            rows[i] =
            [
                ("@world_id", d.WorldId),
                ("@cx", d.ChunkX),
                ("@cy", d.ChunkY),
                ("@rev", (long)d.Revision),
                ("@ver", (int)d.GeneratorVersion),
                ("@payload", d.Payload),
                ("@updated", d.UpdatedAtUtc.ToUnixTimeMilliseconds()),
            ];
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, UpsertSql, rows, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }
}
