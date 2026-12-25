// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Auction;

/// <summary>Whether the sale the window shows can be listed, and if not, what is missing.</summary>
internal static class AuctionSale
{
    /// <summary>The typed price, or 0 while it is not a number.</summary>
    public static long Price(ReadOnlySpan<char> typed) =>
        long.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out long price) ? price : 0L;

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
