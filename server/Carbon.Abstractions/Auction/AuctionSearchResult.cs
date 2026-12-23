// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Auction;

/// <summary>One page of a search.</summary>
/// <param name="Total">Listings matching the search.</param>
/// <param name="Listings">The page.</param>
public sealed record AuctionSearchResult(int Total, IReadOnlyList<AuctionListingRecord> Listings);
