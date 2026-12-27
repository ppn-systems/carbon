// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Auctions;

/// <summary>Order of an auction search (ADR-086 D8).</summary>
public enum AuctionSort : byte
{
    /// <summary>Soonest expiry first.</summary>
    EndingSoon = 0,

    /// <summary>Cheapest first.</summary>
    PriceAscending = 1,

    /// <summary>Dearest first.</summary>
    PriceDescending = 2,
}
