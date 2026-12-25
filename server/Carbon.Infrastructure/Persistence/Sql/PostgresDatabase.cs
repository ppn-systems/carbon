// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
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
    public override async Task ExecuteRowsAsync(
        DbConnection conn, DbTransaction tx, string sql, IReadOnlyList<(string Name, object Value)[]> rows, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return;
        }

        NpgsqlBatch batch = new((NpgsqlConnection)conn, (NpgsqlTransaction)tx);
        await using ConfiguredAsyncDisposable batchScope = batch.ConfigureAwait(false);
        for (int i = 0; i < rows.Count; i++)
        {
            NpgsqlBatchCommand item = new(sql);
            (string Name, object Value)[] row = rows[i];
            for (int j = 0; j < row.Length; j++)
            {
                _ = item.Parameters.AddWithValue(row[j].Name, row[j].Value);
            }

            batch.BatchCommands.Add(item);
        }

        _ = await batch.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override DateTimeOffset ReadTime(DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return reader.GetFieldValue<DateTimeOffset>(ordinal);
    }

    /// <inheritdoc/>
    public override string Larger(string first, string second) => $"GREATEST({first}, {second})";

    /// <inheritdoc/>
    protected override Task UpdateCharacterRowsAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct) =>
        PostgresCharacterStore.WriteBatchAsync((NpgsqlConnection)conn, (NpgsqlTransaction)tx, characters, requireRows, ct);
}
