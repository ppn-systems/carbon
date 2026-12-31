// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>Whether the sale the window shows can be listed, and if not, what is missing.</summary>
internal static class AuctionSale
{
    /// <summary>The typed price, or 0 while it is not a number.</summary>
    public static long Price(ReadOnlySpan<char> typed) =>
        long.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out long price) ? price : 0L;

    /// <summary>
    /// What listing at the typed price costs and brings, by the server's arithmetic on the server's terms; all 0 while the
    /// price is not one the house takes.
    /// </summary>
    public static (long Fee, long Tax, long Proceeds) Charges(ReadOnlySpan<char> typed, in AuctionTerms terms)
    {
        long price = Price(typed);
        if (price < terms.MinPrice || price > terms.MaxPrice)
        {
            return default;
        }

        AuctionConfig config = new() { FeePercent = terms.FeePercent, TaxPercent = terms.TaxPercent, MinFee = terms.MinFee };
        return (AuctionRules.Fee(config, price), AuctionRules.Tax(config, price), AuctionRules.Proceeds(config, price));
    }

    public static AuctionSaleState Check(in ItemSlot item, ReadOnlySpan<char> typed, in AuctionTerms terms)
    {
        if (item.IsEmpty)
        {
            return AuctionSaleState.NoItem;
        }

        long price = Price(typed);
        return price == 0L ? AuctionSaleState.NoPrice
            : price < terms.MinPrice || price > terms.MaxPrice ? AuctionSaleState.PriceOutOfRange
            : AuctionSaleState.Ready;
    }
}
