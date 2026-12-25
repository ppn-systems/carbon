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
    /// <summary>
    /// Loads the rows of the board <paramref name="characterId"/> stands on: those of the newest day that holds an accepted
    /// or unclaimed contract, else those of <paramref name="today"/>.
    /// </summary>
    /// <param name="characterId">Character identifier.</param>
    /// <param name="today">The server's day number.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The persisted rows of that one day, ordered by slot.</returns>
    Task<IReadOnlyList<BountyProgressRecord>> LoadBoardAsync(Guid characterId, int today, CancellationToken ct = default);

    /// <summary>Inserts or updates a single bounty slot record.</summary>
    /// <param name="record">Progress record to persist.</param>
    /// <param name="ct">Cancellation token.</param>
    Task UpsertAsync(BountyProgressRecord record, CancellationToken ct = default);

    /// <summary>
    /// Deletes the rows of days strictly earlier than <paramref name="minDayNumber"/>. The board of a character's day that
    /// holds an accepted or unclaimed contract is kept whole.
    /// </summary>
    /// <param name="minDayNumber">Exclusive upper bound on <c>day_number</c> to purge.</param>
    /// <param name="ct">Cancellation token.</param>
    Task DeleteBeforeDayAsync(int minDayNumber, CancellationToken ct = default);
}
