// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>The house terms the server sent (ADR-086 D3, D4).</summary>
public readonly record struct AuctionTerms(byte FeePercent, byte TaxPercent, long MinFee, long MinPrice, long MaxPrice, byte MaxListings);
