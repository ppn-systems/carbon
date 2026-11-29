// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of the world's gameplay secret (<c>gameplay_secret</c>, ADR-026).</summary>
public sealed class PostgresGameplaySecretStore : IGameplaySecretStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresGameplaySecretStore"/> class.</summary>
    /// <param name="dataSource">Npgsql data source.</param>
    public PostgresGameplaySecretStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    public async Task<byte[]> GetOrCreateAsync(ReadOnlyMemory<byte> candidate, CancellationToken ct = default)
    {
        if (candidate.IsEmpty)
        {
            throw new ArgumentException("The candidate secret must not be empty.", nameof(candidate));
        }

        NpgsqlConnection conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await PersistenceStoreSql.GetOrCreateGameplaySecretAsync(conn, candidate, isSqlite: false, ct).ConfigureAwait(false);
    }
}
