// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Bounties;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Role-segregated daily bounty board port (ADR-077, ISP).
/// </summary>
public interface IWorldBountyService
{
    /// <summary>
    /// Executes a daily bounty board query, accept, abandon, or claim request for <paramref name="connectionId"/>.
    /// </summary>
    /// <param name="connectionId">Requesting player connection identifier.</param>
    /// <param name="action">Requested bounty board action.</param>
    /// <param name="slotIndex">Zero-based contract slot index (<c>0..3</c>).</param>
    /// <param name="tileX">Bounty board tile X coordinate.</param>
    /// <param name="tileY">Bounty board tile Y coordinate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation status, authoritative world day number, and updated daily entries.</returns>
    ValueTask<WorldBountyOutcome> SubmitBountyActionAsync(
        ulong connectionId,
        BountyActionKind action,
        byte slotIndex,
        int tileX,
        int tileY,
        CancellationToken ct = default);
}
