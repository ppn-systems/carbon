// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce.Trading;

namespace Carbon.Abstractions.World.Commerce;

/// <summary>
/// Role-segregated daily bounty board port (ADR-077, ISP).
/// </summary>
public interface IWorldBountyService
{
    /// <summary>Answers with the daily board (ADR-077).</summary>
    ValueTask<WorldBountyOutcome> ListBountiesAsync(ulong connectionId, CancellationToken ct = default);

    /// <summary>Accepts a contract at the board on a tile.</summary>
    ValueTask<WorldBountyOutcome> AcceptBountyAsync(ulong connectionId, byte slotIndex, int tileX, int tileY, CancellationToken ct = default);

    /// <summary>Claims the pay of a contract.</summary>
    ValueTask<WorldBountyOutcome> ClaimBountyAsync(ulong connectionId, byte slotIndex, int tileX, int tileY, CancellationToken ct = default);

    /// <summary>Gives a contract up.</summary>
    ValueTask<WorldBountyOutcome> AbandonBountyAsync(ulong connectionId, byte slotIndex, int tileX, int tileY, CancellationToken ct = default);
}
