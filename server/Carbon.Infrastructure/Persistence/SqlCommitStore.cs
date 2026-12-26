// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence.Sql;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// The lock and the look-up of an operation, for the stores whose commit carries an operation id, so that a commit
/// whose answer was lost can be asked about (ADR-085, ADR-086).
/// </summary>
public abstract class SqlCommitStore
{
    private const int OperationLockClass = 0x434F5053; // "COPS"

    /// <summary>Initializes a new instance of the <see cref="SqlCommitStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    protected SqlCommitStore(SqlDatabase database) => this.Database = database ?? throw new ArgumentNullException(nameof(database));

    /// <summary>The database the store runs on.</summary>
    protected SqlDatabase Database { get; }

    /// <summary>Takes <see cref="SqlDatabase.OperationLockSql"/>: the first statement of a commit that can be looked up later.</summary>
    protected async Task LockOperationAsync(DbConnection conn, DbTransaction tx, Guid operationId, CancellationToken ct)
    {
        if (this.Database.OperationLockSql is not { } sql)
        {
            return;
        }

        Span<byte> id = stackalloc byte[16];
        _ = operationId.TryWriteBytes(id);
        // Two operations with the same key only wait for each other.
        int key = BinaryPrimitives.ReadInt32LittleEndian(id) ^ BinaryPrimitives.ReadInt32LittleEndian(id[4..])
            ^ BinaryPrimitives.ReadInt32LittleEndian(id[8..]) ^ BinaryPrimitives.ReadInt32LittleEndian(id[12..]);
        _ = await SqlStatements.ExecuteAsync(conn, tx, sql, ct, ("@lockClass", OperationLockClass), ("@lockKey", key)).ConfigureAwait(false);
    }

    /// <summary>
    /// Whether <paramref name="countSql"/> finds rows of the operation, once the transaction that wrote them has ended.
    /// Throws, rather than answering no, while it cannot tell.
    /// </summary>
    protected async Task<bool> IsOperationCommittedAsync(string countSql, Guid operationId, CancellationToken ct)
    {
        if (this.Database.OperationLockSql is null)
        {
            return await this.Database.NumberAsync(countSql, ct, ("@op", this.Database.IdValue(operationId))).ConfigureAwait(false) > 0L;
        }

        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        // READ COMMITTED whatever the server's default: the read below must see what ended while the lock waited.
        DbTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        await this.LockOperationAsync(conn, tx, operationId, ct).ConfigureAwait(false);
        return await SqlStatements.NumberAsync(conn, tx, countSql, ct, ("@op", this.Database.IdValue(operationId))).ConfigureAwait(false) > 0L;
    }
}
