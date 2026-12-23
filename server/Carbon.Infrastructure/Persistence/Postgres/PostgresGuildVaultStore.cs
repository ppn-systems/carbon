// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Postgres;

/// <summary>PostgreSQL store of guild vaults (ADR-085).</summary>
public sealed class PostgresGuildVaultStore : SqlGuildVaultStore
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresGuildVaultStore"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresGuildVaultStore(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    protected internal override string OperationLockSql => PostgresOperationLockSql;

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id;

    /// <inheritdoc/>
    protected override Task WriteCharacterAsync(DbConnection conn, DbTransaction tx, CharacterRecord character, CancellationToken ct) =>
        PostgresCharacterStore.WriteBatchAsync((NpgsqlConnection)conn, (NpgsqlTransaction)tx, [character], requireRows: true, ct);
}
