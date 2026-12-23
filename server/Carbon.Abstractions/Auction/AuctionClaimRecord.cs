// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Abstractions.Auction;

/// <summary>One entry of a claim box (ADR-086 D6): the gold of a sale, or an item that came back.</summary>
/// <param name="ListingId">The listing it came from; each listing leaves at most one entry.</param>
/// <param name="Gold">Gold to collect; 0 for an item.</param>
/// <param name="Item">Item to collect; empty for gold.</param>
public sealed record AuctionClaimRecord(long ListingId, long Gold, ItemSlot Item);
