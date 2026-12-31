// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Economy.Auction.Browsing;

/// <summary>The strings of one listing or claim.</summary>
/// <param name="Title">The thing and how many.</param>
/// <param name="Second">Who sells it and how long it stays.</param>
/// <param name="Gold">Its price, or 0 for a claim of things.</param>
internal readonly record struct AuctionRow(string Title, string Second, long Gold);
