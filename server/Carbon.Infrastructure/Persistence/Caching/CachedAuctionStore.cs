// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Contracts.Items;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>Keeps <see cref="CachedCharacterStore"/> right around an auction commit, which writes the character row itself.</summary>
public sealed class CachedAuctionStore : IAuctionStore
{
    private readonly IAuctionStore _inner;
    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="CachedAuctionStore"/> class.</summary>
    /// <param name="inner">The database store.</param>
    /// <param name="characters">The character cache to keep right.</param>
    public CachedAuctionStore(IAuctionStore inner, CachedCharacterStore characters)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <inheritdoc/>
    public Task ExpireAsync(long nowUnixMs, CancellationToken ct = default) => _inner.ExpireAsync(nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default) =>
        _inner.SearchAsync(filter, nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default) => _inner.FindAsync(listingId, ct);

    /// <inheritdoc/>
    public Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default) =>
        _inner.FindClaimAsync(characterId, listingId, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default) =>
        _inner.ListBySellerAsync(characterId, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default) =>
        _inner.ListClaimsAsync(characterId, limit, ct);

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => _inner.IsCommittedAsync(operationId, ct);

    /// <inheritdoc/>
    public Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        return _characters.CommitThroughAsync(commit.Character, () => _inner.CommitAsync(commit, ct), static result => result == AuctionResultCode.Ok);
    }
}
