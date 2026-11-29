// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of the world's gameplay secret (<c>gameplay_secret</c>, ADR-026).</summary>
public sealed class SqliteGameplaySecretStore : IGameplaySecretStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteGameplaySecretStore"/> class.</summary>
    /// <param name="factory">SQLite connection factory.</param>
    public SqliteGameplaySecretStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public async Task<byte[]> GetOrCreateAsync(ReadOnlyMemory<byte> candidate, CancellationToken ct = default)
    {
        if (candidate.IsEmpty)
        {
            throw new ArgumentException("The candidate secret must not be empty.", nameof(candidate));
        }

        SqliteConnection conn = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await PersistenceStoreSql.GetOrCreateGameplaySecretAsync(conn, candidate, isSqlite: true, ct).ConfigureAwait(false);
    }
}
