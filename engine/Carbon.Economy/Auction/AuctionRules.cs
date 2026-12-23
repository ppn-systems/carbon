// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;

namespace Carbon.Economy.Auction;

/// <summary>Pure auction house arithmetic (ADR-086 D4). Prices are bounded by the config, so nothing overflows.</summary>
public static class AuctionRules
{
    /// <summary>Gets whether the price may be asked.</summary>
    public static bool IsPriceAllowed(AuctionConfig config, long price)
    {
        ArgumentNullException.ThrowIfNull(config);
        return price >= config.MinPrice && price <= config.MaxPrice;
    }

    /// <summary>Gets the fee the seller pays to list: rounded down, at least <see cref="AuctionConfig.MinFee"/>.</summary>
    public static long Fee(AuctionConfig config, long price)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Math.Max(config.MinFee, price * config.FeePercent / 100L);
    }

    /// <summary>Gets the tax of a sale, rounded down.</summary>
    public static long Tax(AuctionConfig config, long price)
    {
        ArgumentNullException.ThrowIfNull(config);
        return price * config.TaxPercent / 100L;
    }

    /// <summary>Gets what the seller receives for a sale.</summary>
    public static long Proceeds(AuctionConfig config, long price) => price - Tax(config, price);
}
