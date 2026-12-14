// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Codex;

/// <summary>
/// Role-segregated port for Codex queries (ADR-079, ISP).
/// </summary>
public interface IWorldCodexService
{
    /// <summary>
    /// Queries the character's Codex snapshot.
    /// </summary>
    /// <param name="connectionId">Requesting player connection identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation status and current Codex snapshot.</returns>
    ValueTask<WorldCodexOutcome> QueryCodexAsync(ulong connectionId, CancellationToken ct = default);
}
