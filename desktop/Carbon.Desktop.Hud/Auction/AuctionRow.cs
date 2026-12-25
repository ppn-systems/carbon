// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Auction;

/// <summary>The words and price of one listing row.</summary>
/// <param name="Item">Item name with its forge level, or the gold of a gold claim.</param>
/// <param name="Amount">Stack size above one, otherwise nothing.</param>
/// <param name="Seller">Seller, in search results.</param>
/// <param name="Time">Time left.</param>
/// <param name="Gold">Price, or 0 for a gold claim.</param>
internal readonly record struct AuctionRow(string Item, string Amount, string Seller, string Time, long Gold);
