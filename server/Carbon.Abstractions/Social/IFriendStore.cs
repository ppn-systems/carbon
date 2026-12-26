// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saves friend lists (ADR-060; table <c>friends</c>).</summary>
public interface IFriendStore
{
    /// <summary>Loads a character's friends.</summary>
    /// <param name="characterId">Character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The friends, possibly empty.</returns>
    Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Saves a friendship on both sides.</summary>
    /// <param name="a">One character.</param>
    /// <param name="b">The other character.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default);

    /// <summary>Deletes a friendship on both sides.</summary>
    /// <param name="a">One character id.</param>
    /// <param name="b">The other character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default);
}
