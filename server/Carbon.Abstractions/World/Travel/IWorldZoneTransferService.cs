// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Travel;

/// <summary>
/// Administrative cross-world player transfer service implemented only by multi-world coordinators (LSP / ISP, ADR-065).
/// </summary>
public interface IWorldZoneTransferService
{
    /// <summary>Transfers <paramref name="connectionId"/> to <paramref name="targetWorldId"/> without requiring portal proximity.</summary>
    ValueTask<WorldTransferOutcome> SubmitAdminWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition = null,
        CancellationToken ct = default);
}
