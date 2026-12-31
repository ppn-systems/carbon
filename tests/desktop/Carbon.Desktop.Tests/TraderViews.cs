// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.World.Economy.Trading;

namespace Carbon.Desktop.Tests;

/// <summary>A trader view written as one list per field, which reads well in a test.</summary>
internal static class TraderViews
{
    public static TraderView Of(
        ulong trader, TraderKind kind, long epoch, DateTimeOffset restockAt, ushort[] items, int[] prices, ushort[] left,
        ushort[] sells, int[] sellPrices, bool canRepair, bool usesDiamonds = false) =>
        new(
            trader, kind, epoch, restockAt,
            [.. items.Select((item, i) => new TraderOfferWire { ItemId = item, UnitPrice = prices[i], Remaining = left[i] })],
            Prices(sells, sellPrices), canRepair, usesDiamonds);

    public static TraderPriceWire[] Prices(ushort[] items, int[] prices) =>
        [.. items.Select((item, i) => new TraderPriceWire { ItemId = item, UnitPrice = prices[i] })];
}
