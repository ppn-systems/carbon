// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.Auction;

/// <summary>Saves the auction house (ADR-086 D11; migration <c>0035_auction_house</c>).</summary>
public interface IAuctionStore
{
    /// <summary>Turns every listing that ran out of time into an item in its seller's claim box.</summary>
    Task ExpireAsync(long nowUnixMs, CancellationToken ct = default);

    /// <summary>Searches the active listings that have not expired.</summary>
    Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default);

    /// <summary>Gets an active listing, or <see langword="null"/>.</summary>
    Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default);

    /// <summary>Gets an uncollected claim of a character, or <see langword="null"/>.</summary>
    Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default);

    /// <summary>Gets a character's active listings, soonest expiry first.</summary>
    Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Gets a character's uncollected claims, oldest first.</summary>
    Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default);

    /// <summary>Writes the listing, the claim box and the character in one transaction: all or nothing.</summary>
    /// <returns><see cref="AuctionResultCode.Ok"/> when committed, else why nothing was written.</returns>
    Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default);

    /// <summary>Gets whether the operation's transaction committed.</summary>
    Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default);
}
