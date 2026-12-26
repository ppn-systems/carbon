// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Infrastructure.Persistence.Schema;

/// <summary>What the two databases do differently when <see cref="DatabaseSchema"/> starts on them.</summary>
internal abstract class SchemaDialect
{
    /// <summary>
    /// One number: <c>NULL</c> for an empty database, <c>-1</c> for tables without a version, which another program or an
    /// older build made, and <c>1</c> for a database that records its version.
    /// </summary>
    public abstract string LookSql { get; }

    /// <summary>The type of an id.</summary>
    public abstract string Id { get; }

    /// <summary>The type of a large number.</summary>
    public abstract string Large { get; }

    /// <summary>The type of bytes.</summary>
    public abstract string Bytes { get; }

    /// <summary>The type of a yes or no.</summary>
    public abstract string Flag { get; }

    /// <summary>The literal of no bytes.</summary>
    public abstract string EmptyBytes { get; }

    /// <summary>What the operator does with a database that is refused, after "To start anew, ".</summary>
    public abstract string Remedy { get; }

    /// <summary>Which database the connection is on, as the start of a sentence, without a password.</summary>
    public abstract string Name(DbConnection conn);

    /// <summary>
    /// A connection that cannot write, for a first look where opening a normal one already changes the database;
    /// <see langword="null"/> where it does not or where there is nothing to look at.
    /// </summary>
    public virtual Task<DbConnection?> OpenReadOnlyAsync(CancellationToken ct) => Task.FromResult<DbConnection?>(null);

    /// <summary>Holds off a second server until the transaction ends, where the transaction alone does not.</summary>
    public virtual Task LockAsync(DbConnection conn, DbTransaction tx, CancellationToken ct) => Task.CompletedTask;
}
