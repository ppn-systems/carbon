// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Auctions;

/// <summary>Why an auction request was refused (ADR-086). Values are stable on the wire.</summary>
public enum AuctionResultCode : byte
{
    /// <summary>Done.</summary>
    Ok = 0,

    /// <summary>The character cannot act now: dead, trading, or an earlier save is pending.</summary>
    Unavailable = 1,

    /// <summary>Not next to an auctioneer.</summary>
    OutOfReach = 2,

    /// <summary>The request names no such slot, item or entry.</summary>
    Invalid = 3,

    /// <summary>The bag slot no longer holds what the player saw.</summary>
    SlotChanged = 4,

    /// <summary>The item is perishable or cannot be sold.</summary>
    NotSellable = 5,

    /// <summary>The price is below the lowest or above the highest allowed.</summary>
    PriceOutOfRange = 6,

    /// <summary>Every listing slot is in use.</summary>
    TooManyListings = 7,

    /// <summary>The wallet cannot pay the fee or the price.</summary>
    NotEnoughGold = 8,

    /// <summary>The item does not fit in the bag.</summary>
    BagFull = 9,

    /// <summary>The gold would exceed the wallet cap.</summary>
    WalletFull = 10,

    /// <summary>The listing belongs to the player's account.</summary>
    OwnListing = 11,

    /// <summary>Sold, cancelled or expired meanwhile.</summary>
    ListingGone = 12,

    /// <summary>The listing's price is not the one the player saw.</summary>
    PriceChanged = 13,

    /// <summary>Saving failed; nothing moved.</summary>
    StorageFailed = 14,
}
