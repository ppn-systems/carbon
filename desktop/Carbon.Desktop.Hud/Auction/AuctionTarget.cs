// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Auction;

/// <summary>What the pointer is over in the auction window.</summary>
public enum AuctionTarget
{
    /// <summary>Nothing that reacts.</summary>
    None,

    /// <summary>The close button.</summary>
    Close,

    /// <summary>A tab; the index is the tab.</summary>
    Tab,

    /// <summary>The name search box.</summary>
    Name,

    /// <summary>The category filter.</summary>
    Category,

    /// <summary>The tier filter.</summary>
    Tier,

    /// <summary>The order button.</summary>
    Sort,

    /// <summary>The buy button of a search row.</summary>
    Buy,

    /// <summary>The previous page button.</summary>
    Previous,

    /// <summary>The next page button.</summary>
    Next,

    /// <summary>The cancel button of an own listing.</summary>
    Cancel,

    /// <summary>A bag slot of the sell panel.</summary>
    BagSlot,

    /// <summary>The price box.</summary>
    Price,

    /// <summary>The sell button.</summary>
    Sell,

    /// <summary>The claim button of a claim box entry.</summary>
    Claim,
}
