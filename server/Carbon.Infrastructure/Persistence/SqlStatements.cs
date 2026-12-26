// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// The one way the hand-written SQL stores ask an open connection: run a statement, read one value, read rows, and read
/// an id or a number out of a row. A store that needs a connection of its own asks <c>SqlDatabase</c>.
/// </summary>
internal static class SqlStatements
{
    public static DbCommand Command(DbConnection conn, DbTransaction? tx, string sql, params (string Name, object Value)[] parameters)
    {
        ArgumentNullException.ThrowIfNull(conn);
        ArgumentNullException.ThrowIfNull(parameters);
        DbCommand cmd = conn.CreateCommand();
#pragma warning disable CA2100 // SQL is built from compile-time constants and parameter names; values are parameters.
        cmd.CommandText = sql;
#pragma warning restore CA2100
        cmd.Transaction = tx;
        for (int i = 0; i < parameters.Length; i++)
        {
            DbParameter p = cmd.CreateParameter();
            p.ParameterName = parameters[i].Name;
            p.Value = parameters[i].Value;
            _ = cmd.Parameters.Add(p);
        }

        return cmd;
    }

    /// <summary>Runs a statement and returns the rows it changed.</summary>
    public static async Task<int> ExecuteAsync(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Reads the first column of the first row; <see langword="null"/> when there is none or it is null.</summary>
    public static async Task<object?> ValueAsync(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        object? value = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return value is DBNull ? null : value;
    }

    /// <summary>Reads one number, such as a count; 0 when the statement finds nothing.</summary>
    public static async Task<long> NumberAsync(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters) =>
        Convert.ToInt64(await ValueAsync(conn, tx, sql, ct, parameters).ConfigureAwait(false), CultureInfo.InvariantCulture);

    /// <summary>Hands the rows of a query to <paramref name="row"/> one by one, until it answers <see langword="false"/>.</summary>
    public static async Task ReadAsync(
        DbConnection conn, DbTransaction? tx, string sql, Func<DbDataReader, bool> row, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        ArgumentNullException.ThrowIfNull(row);
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false) && row(reader))
        {
        }
    }

    /// <summary>Reads every row of a query.</summary>
    public static async Task<List<T>> RowsAsync<T>(
        DbConnection conn, DbTransaction? tx, string sql, Func<DbDataReader, T> row, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        List<T> rows = [];
        await ReadAsync(
            conn,
            tx,
            sql,
            reader =>
            {
                rows.Add(row(reader));
                return true;
            },
            ct,
            parameters).ConfigureAwait(false);
        return rows;
    }

    /// <summary>Reads the first row of a query; <see langword="default"/> when it finds none.</summary>
    public static async Task<T?> FirstAsync<T>(
        DbConnection conn, DbTransaction? tx, string sql, Func<DbDataReader, T> row, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        T? first = default;
        await ReadAsync(
            conn,
            tx,
            sql,
            reader =>
            {
                first = row(reader);
                return false;
            },
            ct,
            parameters).ConfigureAwait(false);
        return first;
    }

    /// <summary>Reads an integer column of either database, whatever its width.</summary>
    public static long Number(this DbDataReader reader, int ordinal) =>
        reader.GetFieldType(ordinal) == typeof(int) ? reader.GetInt32(ordinal) : reader.GetInt64(ordinal);

    /// <summary>Reads an id stored as a uuid (PostgreSQL) or as text (SQLite).</summary>
    public static Guid ReadId(this DbDataReader reader, int ordinal)
    {
        object value = reader.GetValue(ordinal);
        return value is Guid id ? id : Guid.Parse((string)value, CultureInfo.InvariantCulture);
    }
}
