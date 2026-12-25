// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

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

    /// <summary>Converts a timestamp to the value the database stores.</summary>
    /// <param name="value">The timestamp.</param>
    /// <returns>The parameter value.</returns>
    public abstract object TimeValue(DateTimeOffset value);

    /// <summary>Runs one statement once for each row, inside an open transaction.</summary>
    /// <param name="conn">Open connection.</param>
    /// <param name="tx">The transaction the rows belong to.</param>
    /// <param name="sql">The statement.</param>
    /// <param name="rows">The parameters of each run, under the same names in the same order; none runs nothing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public abstract Task ExecuteRowsAsync(
        DbConnection conn, DbTransaction tx, string sql, IReadOnlyList<(string Name, object Value)[]> rows, CancellationToken ct);

    /// <summary>Converts a stored timestamp back.</summary>
    /// <param name="reader">The row.</param>
    /// <param name="ordinal">The column.</param>
    /// <returns>The timestamp.</returns>
    public abstract DateTimeOffset ReadTime(DbDataReader reader, int ordinal);

    /// <summary>Runs one statement on a connection of its own.</summary>
    /// <param name="sql">The statement.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="parameters">Its parameters.</param>
    /// <returns>The rows it changed.</returns>
    public async Task<int> ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = SqlStatements.Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The expression of the larger of two values.</summary>
    /// <param name="first">One expression.</param>
    /// <param name="second">The other expression.</param>
    /// <returns>The SQL text.</returns>
    public abstract string Larger(string first, string second);

    /// <summary>Updates character rows inside an open transaction, as the character store writes them.</summary>
    /// <param name="conn">Open connection.</param>
    /// <param name="tx">The commit's transaction.</param>
    /// <param name="characters">The records; none writes nothing.</param>
    /// <param name="requireRows">Whether a record without a row fails the commit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the rows are written.</returns>
    public Task WriteCharactersAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(characters);
        return characters.Count == 0 ? Task.CompletedTask : this.UpdateCharacterRowsAsync(conn, tx, characters, requireRows, ct);
    }

    /// <summary>The write behind <see cref="WriteCharactersAsync"/>, for at least one record.</summary>
    protected abstract Task UpdateCharacterRowsAsync(
        DbConnection conn, DbTransaction tx, IReadOnlyList<CharacterRecord> characters, bool requireRows, CancellationToken ct);
}
