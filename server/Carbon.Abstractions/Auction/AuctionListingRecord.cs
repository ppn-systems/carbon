// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Abstractions.Auction;

/// <summary>One saved listing (ADR-086 D11).</summary>
/// <param name="ListingId">Positive id.</param>
/// <param name="SellerId">Selling character.</param>
/// <param name="SellerAccount">The seller's account: none of its characters may buy.</param>
/// <param name="SellerName">Public name.</param>
/// <param name="Item">The consigned stack, every field kept.</param>
/// <param name="Category">Item category, for the search.</param>
/// <param name="Tier">Item tier (items.json), for the search.</param>
/// <param name="Price">Price of the whole stack.</param>
/// <param name="ExpiresAtUnixMs">When it expires.</param>
public sealed record AuctionListingRecord(
    long ListingId,
    Guid SellerId,
    Guid SellerAccount,
    string SellerName,
    ItemSlot Item,
    byte Category,
    byte Tier,
    long Price,
    long ExpiresAtUnixMs);
