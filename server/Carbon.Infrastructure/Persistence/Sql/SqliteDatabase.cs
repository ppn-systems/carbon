// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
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
    public override async Task ExecuteRowsAsync(
        DbConnection conn, DbTransaction tx, string sql, IReadOnlyList<(string Name, object Value)[]> rows, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count == 0)
        {
            return;
        }

        // In process there is no round trip to save: one prepared command runs for every row.
        DbCommand cmd = SqlStatements.Command(conn, tx, sql, rows[0]);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        await cmd.PrepareAsync(ct).ConfigureAwait(false);
        for (int i = 0; i < rows.Count; i++)
        {
            (string Name, object Value)[] row = rows[i];
            for (int j = 0; j < row.Length; j++)
            {
                cmd.Parameters[j].Value = row[j].Value;
            }

            _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public override DateTimeOffset ReadTime(DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(ordinal));
    }

    /// <inheritdoc/>
    public override string Larger(string first, string second) => $"MAX({first}, {second})";

    /// <inheritdoc/>
    protected override Task UpdateCharacterRowsAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct) =>
        SqliteCharacterStore.WriteBatchAsync((SqliteConnection)conn, (SqliteTransaction)tx, characters, requireRows, ct);
}
