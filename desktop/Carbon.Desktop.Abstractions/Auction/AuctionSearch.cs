// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>What the player asked the search for.</summary>
/// <param name="Page">Zero-based page.</param>
/// <param name="Category">Item category, or <see cref="ItemCategory.None"/> for every category.</param>
/// <param name="Tier">Item tier, or <see cref="AuctionLimits.Any"/>.</param>
/// <param name="Sort">Order.</param>
/// <param name="ItemIds">Items the typed name matches; empty for every item.</param>
public sealed record AuctionSearch(ushort Page, ItemCategory Category, byte Tier, AuctionSort Sort, IReadOnlyList<ushort> ItemIds)
{
    /// <summary>Gets the first page of everything, soonest expiry first.</summary>
    public static AuctionSearch All { get; } = new(0, ItemCategory.None, AuctionLimits.Any, AuctionSort.EndingSoon, []);
}
