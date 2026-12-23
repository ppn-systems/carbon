// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items;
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

/// <summary>The house terms the server sent (ADR-086 D3, D4).</summary>
public readonly record struct AuctionTerms(byte FeePercent, byte TaxPercent, long MinFee, long MinPrice, long MaxPrice, byte MaxListings);

/// <summary>What the player asked the search for.</summary>
/// <param name="Page">Zero-based page.</param>
/// <param name="Category">Item category, or <see cref="AuctionLimits.Any"/>.</param>
/// <param name="Tier">Item tier, or <see cref="AuctionLimits.Any"/>.</param>
/// <param name="Sort">Order.</param>
/// <param name="ItemIds">Items the typed name matches; empty for every item.</param>
public sealed record AuctionSearch(ushort Page, byte Category, byte Tier, AuctionSort Sort, IReadOnlyList<ushort> ItemIds)
{
    /// <summary>Gets the first page of everything, soonest expiry first.</summary>
    public static AuctionSearch All { get; } = new(0, AuctionLimits.Any, AuctionLimits.Any, AuctionSort.EndingSoon, []);
}

/// <summary>Everything the auction window shows, replaced whole on each push.</summary>
/// <param name="Terms">Fee, tax and limits.</param>
/// <param name="Page">Page shown.</param>
/// <param name="Total">Listings matching the search.</param>
/// <param name="Found">The page's listings.</param>
/// <param name="Mine">The character's own listings.</param>
/// <param name="Claims">The character's claim box.</param>
public sealed record AuctionContents(
    AuctionTerms Terms,
    int Page,
    int Total,
    IReadOnlyList<AuctionEntry> Found,
    IReadOnlyList<AuctionEntry> Mine,
    IReadOnlyList<AuctionEntry> Claims);

/// <summary>One answer from the server.</summary>
/// <param name="Request">What was asked.</param>
/// <param name="Result">How it went.</param>
public readonly record struct AuctionReply(AuctionRequestKind Request, AuctionResultCode Result);
