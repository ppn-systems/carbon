// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Auctions;

/// <summary>One active listing found by a search.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct AuctionListingWire
{
    /// <summary>Listing id.</summary>
    [SerializeOrder(0)]
    public ulong ListingId { get; set; }

    /// <summary>Price.</summary>
    [SerializeOrder(1)]
    public long Price { get; set; }

    /// <summary>Seconds until expiry.</summary>
    [SerializeOrder(2)]
    public int SecondsLeft { get; set; }

    /// <summary>The seller.</summary>
    [SerializeOrder(3)]
    public string SellerName { get; set; }

    /// <summary>Whether the listing is of the recipient's account.</summary>
    [SerializeOrder(4)]
    public bool IsOwn { get; set; }

    /// <summary>The item.</summary>
    [SerializeOrder(5)]
    public ItemStackWire Stack { get; set; }
}
