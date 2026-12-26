// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Writes the rows of a world's save that belong together (ADR-103 D9, ADR-175 D7).</summary>
public interface IWorldRowsStore
{
    /// <summary>
    /// Writes them in one transaction. A character that has no row is left out; its board, if the commit carries one, is
    /// written all the same.
    /// </summary>
    Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default);
}
