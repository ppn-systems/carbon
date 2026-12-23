// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Config;

/// <summary>Auction house tunables (<c>economy.json → auction</c>, ADR-086 D3, D4). Server-only.</summary>
public sealed record AuctionConfig
{
    /// <summary>Gets the listing fee in percent of the price; never refunded.</summary>
    public int FeePercent { get; set; } = 2;

    /// <summary>Gets the lowest listing fee.</summary>
    public long MinFee { get; set; } = 1;

    /// <summary>Gets the tax in percent taken from the seller on a sale.</summary>
    public int TaxPercent { get; set; } = 5;

    /// <summary>Gets how many listings one character may have active.</summary>
    public int MaxListings { get; set; } = 10;

    /// <summary>Gets how long a listing stays, in hours.</summary>
    public int ListingHours { get; set; } = 48;

    /// <summary>Gets the lowest price.</summary>
    public long MinPrice { get; set; } = 1;

    /// <summary>Gets the highest price.</summary>
    public long MaxPrice { get; set; } = 100_000_000;

    internal bool IsValid() =>
        this.FeePercent is >= 0 and <= 100 && this.TaxPercent is >= 0 and <= 100 && this.MinFee >= 0 &&
        this.MaxListings is >= 1 and <= byte.MaxValue && this.ListingHours is >= 1 and <= 24 * 30 &&
        this.MinPrice >= 1 && this.MaxPrice >= this.MinPrice && this.MaxPrice <= uint.MaxValue && this.MinFee <= uint.MaxValue;
}
