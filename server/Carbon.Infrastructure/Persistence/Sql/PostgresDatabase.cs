// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Postgres;
using Npgsql;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>PostgreSQL: ids are <c>UUID</c>, times are <c>TIMESTAMPTZ</c>, and many rows go in one batch.</summary>
public sealed class PostgresDatabase : SqlDatabase
{
    private readonly NpgsqlDataSource _dataSource;

    /// <summary>Initializes a new instance of the <see cref="PostgresDatabase"/> class.</summary>
    /// <param name="dataSource">Where connections come from.</param>
    public PostgresDatabase(NpgsqlDataSource dataSource) =>
        _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));

    /// <inheritdoc/>
    /// <remarks>The two-key form has its own key space, so it never meets the schema creation's single-key lock.</remarks>
    public override string OperationLockSql => "SELECT pg_advisory_xact_lock(@lockClass, @lockKey);";

    /// <inheritdoc/>
    public override async Task<DbConnection> OpenAsync(CancellationToken ct) =>
        await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);

    /// <inheritdoc/>
    public override object IdValue(Guid id) => id;

    /// <inheritdoc/>
    public override object TimeValue(DateTimeOffset value) => value;

    /// <inheritdoc/>
    protected override Task UpdateCharacterRowsAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct) =>
        PostgresCharacterStore.WriteBatchAsync((NpgsqlConnection)conn, (NpgsqlTransaction)tx, characters, requireRows, ct);
}
