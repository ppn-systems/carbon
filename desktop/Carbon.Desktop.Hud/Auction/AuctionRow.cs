// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Auction;

/// <summary>One drawn row of the window.</summary>
/// <param name="Item">Item name with forge level and quantity, or the gold of a gold claim.</param>
/// <param name="Seller">Seller, in search results.</param>
/// <param name="Time">Time left.</param>
/// <param name="Price">Price.</param>
public readonly record struct AuctionRow(string Item, string Seller, string Time, string Price);
