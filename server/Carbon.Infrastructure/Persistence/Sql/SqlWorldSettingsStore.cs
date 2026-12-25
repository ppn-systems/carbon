// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The world's terrain settings in SQL (table <c>world_settings</c>, ADR-128).</summary>
public sealed class SqlWorldSettingsStore : IWorldSettingsStore
{
    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlWorldSettingsStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlWorldSettingsStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<WorldSettingsRecord> GetOrCreateAsync(WorldSettingsRecord candidate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        _ = await _database.ExecuteAsync(
            PersistenceStoreSql.WorldSettingsInsertIfAbsentSql,
            ct,
            ("@seed", unchecked((long)candidate.Seed)),
            ("@frequency", (double)candidate.Frequency),
            ("@tile", (double)candidate.TileSize),
            ("@created", _database.TimeValue(DateTimeOffset.UtcNow))).ConfigureAwait(false);

        DbConnection conn = await _database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, PersistenceStoreSql.WorldSettingsSelectSql);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        return await reader.ReadAsync(ct).ConfigureAwait(false)
            ? new WorldSettingsRecord(unchecked((ulong)reader.GetInt64(0)), (float)reader.GetDouble(1), (float)reader.GetDouble(2))
            : throw new InvalidOperationException("world_settings has no row after insert.");
    }
}
