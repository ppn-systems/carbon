// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// What differs between the databases a store runs on. It is the only class that knows which one that is, and it knows no
/// table: a store holds its own SQL text and asks here for the values and the statements the two write differently.
/// </summary>
public abstract class SqlDatabase
{
    /// <summary>
    /// Locks one operation id until the transaction ends, or <see langword="null"/> where a commit has ended by the time
    /// its caller hears of it (SQLite, in process). A server database can still be committing when the answer is lost, so
    /// the commit takes this lock before any write and the look-up takes it before it reads.
    /// </summary>
    public virtual string? OperationLockSql => null;

    /// <summary>Opens a connection.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open connection the caller disposes.</returns>
    public abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Converts an id to the value the database stores.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The parameter value.</returns>
    public abstract object IdValue(Guid id);

    /// <summary>Runs one statement once for each row, inside an open transaction.</summary>
    /// <param name="conn">Open connection.</param>
    /// <param name="tx">The transaction the rows belong to.</param>
    /// <param name="sql">The statement.</param>
    /// <param name="rows">The parameters of each run, under the same names in the same order; none runs nothing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The rows the runs changed.</returns>
    public abstract Task<int> ExecuteRowsAsync(
        DbConnection conn, DbTransaction tx, string sql, IReadOnlyList<(string Name, object Value)[]> rows, CancellationToken ct);

    /// <summary>Runs one statement on a connection of its own.</summary>
    /// <param name="sql">The statement.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The rows it changed.</returns>
    public async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await SqlStatements.ExecuteAsync(conn, null, sql, ct, parameters).ConfigureAwait(false);
    }

    /// <summary>Reads one value on a connection of its own; <see langword="null"/> when there is none.</summary>
    /// <param name="sql">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The first column of the first row.</returns>
    public async Task<object?> ValueAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await SqlStatements.ValueAsync(conn, null, sql, ct, parameters).ConfigureAwait(false);
    }

    /// <summary>Reads one number, such as a count, on a connection of its own.</summary>
    /// <param name="sql">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The number; 0 when the query finds nothing.</returns>
    public async Task<long> NumberAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await SqlStatements.NumberAsync(conn, null, sql, ct, parameters).ConfigureAwait(false);
    }

    /// <summary>Reads every row of a query on a connection of its own.</summary>
    /// <typeparam name="T">What a row becomes.</typeparam>
    /// <param name="sql">The query.</param>
    /// <param name="row">Reads one row.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The rows, possibly none.</returns>
    public async Task<List<T>> RowsAsync<T>(string sql, Func<DbDataReader, T> row, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await SqlStatements.RowsAsync(conn, null, sql, row, ct, parameters).ConfigureAwait(false);
    }

    /// <summary>Reads the first row of a query on a connection of its own.</summary>
    /// <typeparam name="T">What the row becomes.</typeparam>
    /// <param name="sql">The query.</param>
    /// <param name="row">Reads the row.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The row, or <see langword="default"/> when the query finds none.</returns>
    public async Task<T?> FirstAsync<T>(string sql, Func<DbDataReader, T> row, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        return await SqlStatements.FirstAsync(conn, null, sql, row, ct, parameters).ConfigureAwait(false);
    }

    /// <summary>What orders rows of the same time by the order they were inserted in.</summary>
    /// <param name="otherwise">The column that orders them where the database keeps no such order.</param>
    /// <returns>A column name.</returns>
    public abstract string InsertionOrder(string otherwise);

    /// <summary>The expression of the larger of two values.</summary>
    /// <param name="first">One expression.</param>
    /// <param name="second">The other expression.</param>
    /// <returns>The SQL text.</returns>
    public abstract string Larger(string first, string second);
}
