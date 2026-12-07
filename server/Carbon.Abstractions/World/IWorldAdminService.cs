// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>
/// Tick-safe administrative world service executed on the owning world's fixed tick queue (ADR-065).
/// </summary>
public interface IWorldAdminService
{
    /// <summary>Gets the canonical identifiers of all loaded worlds hosted by this server.</summary>
    IReadOnlyList<string> WorldIds { get; }

    /// <summary>Submits an administrative action onto the owning world's fixed-tick queue.</summary>
    ValueTask<AdminWorldOutcome> SubmitAdminActionAsync(
        AdminWorldRequest request,
        string? worldId = null,
        CancellationToken ct = default);

    /// <summary>Transfers <paramref name="connectionId"/> to <paramref name="targetWorldId"/> without requiring portal proximity.</summary>
    ValueTask<WorldTransferOutcome> SubmitAdminWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition = null,
        CancellationToken ct = default);

    /// <summary>Gets the latest authoritative time/weather snapshot for <paramref name="worldId"/> (or default world).</summary>
    WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null);
}
