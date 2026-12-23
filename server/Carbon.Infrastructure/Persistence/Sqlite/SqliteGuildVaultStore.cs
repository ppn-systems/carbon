// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>SQLite store of guild vaults (ADR-085).</summary>
public sealed class SqliteGuildVaultStore : SqlGuildVaultStore
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteGuildVaultStore"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteGuildVaultStore(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    protected override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _factory.OpenAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    protected override object IdValue(Guid id) => id.ToString("D");

    /// <inheritdoc/>
    protected override Task WriteCharacterAsync(DbConnection conn, DbTransaction tx, CharacterRecord character, CancellationToken ct) =>
        SqliteCharacterStore.WriteBatchAsync((SqliteConnection)conn, (SqliteTransaction)tx, [character], requireRows: true, ct);
}
