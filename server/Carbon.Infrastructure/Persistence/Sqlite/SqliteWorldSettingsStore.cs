// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of the world's terrain settings (<c>world_settings</c>, ADR-128).</summary>
public sealed class SqliteWorldSettingsStore : IWorldSettingsStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteWorldSettingsStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteWorldSettingsStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<WorldSettingsRecord> GetOrCreateAsync(WorldSettingsRecord candidate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await PersistenceStoreSql.GetOrCreateWorldSettingsAsync(conn, candidate, isSqlite: true, ct).ConfigureAwait(false);
    }
}
