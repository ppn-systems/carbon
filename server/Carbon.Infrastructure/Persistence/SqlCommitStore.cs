// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Data;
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
    /// <summary>
    /// The PostgreSQL statement behind <see cref="OperationLockSql"/>. The two-key form has its own key space, so it never
    /// meets the schema migrator's single-key lock.
    /// </summary>
    protected const string PostgresOperationLockSql = "SELECT pg_advisory_xact_lock(@lockClass, @lockKey);";

    private const int OperationLockClass = 0x434F5053; // "COPS"

    /// <summary>
    /// Locks one operation id until the transaction ends, or <see langword="null"/> where a commit has ended by the time
    /// its caller hears of it (SQLite, in process). A server database can still be committing when the answer is lost, so
    /// the commit takes this lock before any write and the look-up takes it before it reads.
    /// </summary>
    protected internal virtual string? OperationLockSql => null;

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

    /// <summary>Takes <see cref="OperationLockSql"/>: the first statement of a commit that can be looked up later.</summary>
    protected async Task LockOperationAsync(DbConnection conn, DbTransaction tx, Guid operationId, CancellationToken ct)
    {
        if (this.OperationLockSql is not { } sql)
        {
            return;
        }

        Span<byte> id = stackalloc byte[16];
        _ = operationId.TryWriteBytes(id);
        // Two operations with the same key only wait for each other.
        int key = BinaryPrimitives.ReadInt32LittleEndian(id) ^ BinaryPrimitives.ReadInt32LittleEndian(id[4..])
            ^ BinaryPrimitives.ReadInt32LittleEndian(id[8..]) ^ BinaryPrimitives.ReadInt32LittleEndian(id[12..]);
        _ = await ExecuteAsync(conn, tx, sql, ct, ("@lockClass", OperationLockClass), ("@lockKey", key)).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether <paramref name="countSql"/> finds rows of the operation, once the transaction that wrote them has ended.
    /// Throws, rather than answering no, while it cannot tell.
    /// </summary>
    protected async Task<bool> IsOperationCommittedAsync(string countSql, Guid operationId, CancellationToken ct)
    {
        if (this.OperationLockSql is null)
        {
            return await this.ScalarAsync(countSql, ct, ("@op", this.IdValue(operationId))).ConfigureAwait(false) > 0L;
        }

        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        // READ COMMITTED whatever the server's default: the read below must see what ended while the lock waited.
        DbTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.LockOperationAsync(conn, tx, operationId, ct).ConfigureAwait(false);
        DbCommand cmd = Command(conn, tx, countSql, ("@op", this.IdValue(operationId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture) > 0L;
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
