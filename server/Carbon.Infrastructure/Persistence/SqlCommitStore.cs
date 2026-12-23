// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Shared ADO.NET plumbing of the stores whose commit writes the character row together with their own tables
/// (ADR-085, ADR-086).
/// </summary>
public abstract class SqlCommitStore
{
    /// <summary>Opens a connection.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open connection the caller disposes.</returns>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Converts an id to the value the provider stores.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The parameter value.</returns>
    protected abstract object IdValue(Guid id);

    /// <summary>Updates the character row inside <paramref name="tx"/>.</summary>
    /// <param name="conn">Open connection.</param>
    /// <param name="tx">The commit's transaction.</param>
    /// <param name="character">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the row is written.</returns>
    protected abstract Task WriteCharacterAsync(DbConnection conn, DbTransaction tx, CharacterRecord character, CancellationToken ct);

    /// <summary>Reads an integer column of either provider.</summary>
    protected static long Number(DbDataReader reader, int ordinal)
    {
        ArgumentNullException.ThrowIfNull(reader);
        return Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
    }

    /// <summary>Creates a command with its parameters.</summary>
    protected static DbCommand Command(DbConnection conn, DbTransaction? tx, string sql, params (string Name, object Value)[] parameters)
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

    /// <summary>Runs a statement inside the transaction and returns the rows it changed.</summary>
    protected static async Task<int> ExecuteAsync(
        DbConnection conn, DbTransaction tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Reads one number on its own connection.</summary>
    protected async Task<long> ScalarAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }
}
