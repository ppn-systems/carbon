// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Inventory;

namespace Carbon.Abstractions.Auction;

/// <summary>One search (ADR-086 D8).</summary>
/// <param name="Page">Zero-based page.</param>
/// <param name="Category">Item category, or <see cref="ItemCategory.None"/> for any.</param>
/// <param name="Tier">Item tier, or 255 for any.</param>
/// <param name="Sort">Order.</param>
/// <param name="ItemIds">Items the name search matched; empty means no name search.</param>
public readonly record struct AuctionFilter(int Page, ItemCategory Category, byte Tier, AuctionSort Sort, IReadOnlyList<ushort> ItemIds);
