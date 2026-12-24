// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persistence store for per-character daily bounty board progress (ADR-077).
/// </summary>
public interface IBountyStore
{
    /// <summary>Loads all bounty slot records for <paramref name="characterId"/> on <paramref name="dayNumber"/>.</summary>
    /// <param name="characterId">Character identifier.</param>
    /// <param name="dayNumber">World day number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The character's persisted slot records for that day.</returns>
    Task<IReadOnlyList<BountyProgressRecord>> LoadByCharacterDayAsync(Guid characterId, int dayNumber, CancellationToken ct = default);

    /// <summary>Inserts or updates a single bounty slot record.</summary>
    /// <param name="record">Progress record to persist.</param>
    /// <param name="ct">Cancellation token.</param>
    Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default);

    /// <summary>Deletes stale bounty records from days strictly earlier than <paramref name="minDayNumber"/>.</summary>
    /// <param name="minDayNumber">Exclusive upper bound on <c>day_number</c> to purge.</param>
    /// <param name="ct">Cancellation token.</param>
    Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default);
}
