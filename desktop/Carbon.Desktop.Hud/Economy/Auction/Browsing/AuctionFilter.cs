// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>The filter whose list is open below its chip.</summary>
public enum AuctionFilter : byte
{
    /// <summary>No list is open.</summary>
    None,

    /// <summary>The item category.</summary>
    Category,

    /// <summary>The item tier.</summary>
    Tier,

    /// <summary>The order.</summary>
    Sort,
}
