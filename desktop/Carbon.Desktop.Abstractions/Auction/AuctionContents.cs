// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>Everything the auction window shows, replaced whole on each push.</summary>
/// <param name="Terms">Fee, tax and limits.</param>
/// <param name="Page">Page shown.</param>
/// <param name="Total">Listings matching the search.</param>
/// <param name="Found">The page's listings.</param>
/// <param name="Mine">The character's own listings.</param>
/// <param name="Claims">The character's claim box.</param>
public sealed record AuctionContents(
    AuctionTerms Terms,
    int Page,
    int Total,
    IReadOnlyList<AuctionEntry> Found,
    IReadOnlyList<AuctionEntry> Mine,
    IReadOnlyList<AuctionEntry> Claims);
