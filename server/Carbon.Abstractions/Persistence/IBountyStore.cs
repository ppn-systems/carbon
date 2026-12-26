// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Economy.Bounties;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persistence store of the daily bounty boards, one per character (ADR-077). Whether a stored board still stands on today
/// is for <see cref="BountyDay"/> to say.
/// </summary>
public interface IBountyStore
{
    /// <summary>The stored board of <paramref name="characterId"/>, or <see langword="null"/>.</summary>
    /// <param name="characterId">Character identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Saves the boards, all of them or none.</summary>
    /// <param name="boards">The boards, each of another character.</param>
    /// <param name="ct">Cancellation token.</param>
    Task SaveBoardsAsync(IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct = default);

    /// <summary>Forgets every board that holds no contract.</summary>
    /// <param name="ct">Cancellation token.</param>
    Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default);
}
