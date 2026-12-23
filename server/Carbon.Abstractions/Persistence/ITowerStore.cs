// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>Store of challenge tower progress (ADR-095 D8). Runs in progress are never stored.</summary>
public interface ITowerStore
{
    /// <summary>Loads a character's progress; all zero when there is none.</summary>
    Task<TowerProgressRecord> LoadAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Raises the highest cleared floor; a lower value changes nothing.</summary>
    Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default);

    /// <summary>Marks a milestone paid for a week, atomically.</summary>
    /// <returns><see langword="false"/> when it already was.</returns>
    Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default);

    /// <summary>Takes back a claim whose reward could not be paid.</summary>
    Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default);
}
