// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence;

/// <summary>Builds the commands and reads the ids of the hand-written SQL stores.</summary>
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

    public static async Task ExecuteAsync(DbConnection conn, DbTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        _ = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Reads an id stored as a uuid (PostgreSQL) or as text (SQLite).</summary>
    public static Guid ReadId(DbDataReader reader, int ordinal)
    {
        object value = reader.GetValue(ordinal);
        return value is Guid id ? id : Guid.Parse((string)value, CultureInfo.InvariantCulture);
    }
}
