// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Auction;

/// <summary>A character's listings and claim box with the house terms.</summary>
public sealed record AuctionOwnView(
    byte FeePercent,
    byte TaxPercent,
    long MinFee,
    long MinPrice,
    long MaxPrice,
    byte MaxListings,
    IReadOnlyList<AuctionListingRecord> Listings,
    IReadOnlyList<AuctionClaimRecord> Claims,
    long NowUnixMs);
