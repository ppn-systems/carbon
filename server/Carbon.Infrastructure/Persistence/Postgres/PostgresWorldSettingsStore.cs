// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of the world's terrain settings (<c>world_settings</c>, ADR-128).</summary>
public sealed class PostgresWorldSettingsStore : IWorldSettingsStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresWorldSettingsStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresWorldSettingsStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<WorldSettingsRecord> GetOrCreateAsync(WorldSettingsRecord candidate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await PersistenceStoreSql.GetOrCreateWorldSettingsAsync(conn, candidate, isSqlite: false, ct).ConfigureAwait(false);
    }
}
