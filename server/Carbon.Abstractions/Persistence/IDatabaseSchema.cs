// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// The schema of the configured database, checked at server startup.
/// </summary>
public interface IDatabaseSchema
{
    /// <summary>
    /// Creates the schema in an empty database; a database that already has this build's schema is left alone.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="SchemaVersionException">The database has the schema of another version; nothing was changed.</exception>
    Task EnsureAsync(CancellationToken ct = default);
}
