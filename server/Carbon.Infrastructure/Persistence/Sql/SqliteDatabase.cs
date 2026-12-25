// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>SQLite: ids are text and times are Unix milliseconds.</summary>
public sealed class SqliteDatabase : SqlDatabase
{
    private readonly SqliteConnectionFactory _factory;

    /// <summary>Initializes a new instance of the <see cref="SqliteDatabase"/> class.</summary>
    /// <param name="factory">Where connections come from.</param>
    public SqliteDatabase(SqliteConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    /// <inheritdoc/>
    public override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _factory.OpenAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public override object IdValue(Guid id) => id.ToString("D");

    /// <inheritdoc/>
    public override object TimeValue(DateTimeOffset value) => value.ToUnixTimeMilliseconds();

    /// <inheritdoc/>
    protected override Task UpdateCharacterRowsAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct) =>
        SqliteCharacterStore.WriteBatchAsync((SqliteConnection)conn, (SqliteTransaction)tx, characters, requireRows, ct);
}
