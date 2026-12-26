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
        SELECT chunk_x, chunk_y, revision, generator_version, payload, world_id
        FROM world_chunk_deltas;
        """;

    internal const string UpsertSql = """
        INSERT INTO world_chunk_deltas (world_id, chunk_x, chunk_y, revision, generator_version, payload)
        VALUES (@world_id, @cx, @cy, @rev, @ver, @payload)
        ON CONFLICT (world_id, chunk_x, chunk_y) DO UPDATE
        SET revision = excluded.revision,
            generator_version = excluded.generator_version,
            payload = excluded.payload;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlChunkDeltaStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlChunkDeltaStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ChunkDeltaRecord>> LoadAllAsync(CancellationToken ct = default) =>
        await _database.RowsAsync(LoadAllSql, ReadDelta, ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task SaveBatchAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deltas);
        if (deltas.Count == 0)
        {
            return;
        }

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await _database.ExecuteRowsAsync(conn, tx, UpsertSql, Rows(deltas), ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The parameters of <see cref="UpsertSql"/> for each delta; a farm commit writes its chunks with them too.</summary>
    internal static (string Name, object Value)[][] Rows(IReadOnlyList<ChunkDeltaRecord> deltas)
    {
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
            ];
        }

        return rows;
    }

    private static ChunkDeltaRecord ReadDelta(DbDataReader reader) => new(
        (int)reader.Number(0),
        (int)reader.Number(1),
        (uint)reader.Number(2),
        (ushort)reader.Number(3),
        reader.GetFieldValue<byte[]>(4),
        reader.GetString(5));
}
