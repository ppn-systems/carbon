// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.Auction;

/// <summary>One listing or claim as the server sent it.</summary>
/// <param name="Id">Listing or claim id.</param>
/// <param name="Gold">Price of a listing, or the gold of a gold claim (0 for an item claim).</param>
/// <param name="SecondsLeft">Time left when sent; 0 for a claim.</param>
/// <param name="Seller">Seller name (search results only).</param>
/// <param name="Own">Whether the listing is of the player's account.</param>
/// <param name="Item">The stack; empty for a gold claim.</param>
public readonly record struct AuctionEntry(ulong Id, long Gold, int SecondsLeft, string Seller, bool Own, ItemSlot Item);
