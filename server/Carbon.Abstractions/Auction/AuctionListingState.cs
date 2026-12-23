// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Auction;

/// <summary>State of a listing; it leaves <see cref="Active"/> exactly once (ADR-086 D7). Stored in the database.</summary>
public enum AuctionListingState : byte
{
    /// <summary>For sale.</summary>
    Active = 0,

    /// <summary>Bought.</summary>
    Sold = 1,

    /// <summary>Ran out of time.</summary>
    Expired = 2,

    /// <summary>Taken down by the seller.</summary>
    Cancelled = 3,
}
