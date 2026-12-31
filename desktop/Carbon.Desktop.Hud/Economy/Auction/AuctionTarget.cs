// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Auction;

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

    /// <summary>A filter chip; the index is the filter.</summary>
    Filter,

    /// <summary>A choice of the open list; the index is its place.</summary>
    Option,

    /// <summary>A listing; the index is its place.</summary>
    Row,

    /// <summary>The buy button of the pane.</summary>
    Buy,

    /// <summary>The previous page button.</summary>
    Previous,

    /// <summary>The next page button.</summary>
    Next,

    /// <summary>A bag slot of the sell page.</summary>
    BagSlot,

    /// <summary>The price box.</summary>
    Price,

    /// <summary>The pane's button on the own page: list, or take down.</summary>
    PaneButton,

    /// <summary>The claim button of a claim box entry; the index is the entry.</summary>
    Claim,
}
