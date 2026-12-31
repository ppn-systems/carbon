// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Contracts.Items.Auctions;
using Carbon.Items.Containers;

namespace Carbon.Abstractions.Auction;

/// <summary>
/// One auction step between the auction side and the world (ADR-086 D7): the request, filled in by the world tick with who
/// asks, what moves and the character record to save with it.
/// </summary>
public sealed class AuctionTicket : IPreparedTicket<AuctionTicket>
{
    /// <summary>Gets the sender's connection.</summary>
    public required ulong ConnectionId { get; init; }

    /// <summary>Gets what to do; <see cref="AuctionRequestKind.Query"/> only identifies the sender.</summary>
    public required AuctionRequestKind Kind { get; init; }

    /// <summary>Gets the source bag slot of a create.</summary>
    public int BagSlot { get; init; } = -1;

    /// <summary>Gets the item the source slot must hold.</summary>
    public ushort ExpectedItemId { get; init; }

    /// <summary>Gets the quantity the source slot must hold.</summary>
    public int ExpectedQuantity { get; init; }

    /// <summary>Gets the price: asked for by a create, paid by a buy.</summary>
    public long Price { get; init; }

    /// <summary>Gets the listing fee of a create.</summary>
    public long Fee { get; init; }

    /// <summary>Gets the listing bought or cancelled.</summary>
    public AuctionListingRecord? Listing { get; init; }

    /// <summary>Gets the claim collected.</summary>
    public AuctionClaimRecord? Claim { get; init; }

    /// <summary>Gets or sets the outcome of the tick's checks.</summary>
    public AuctionResultCode Result { get; set; } = AuctionResultCode.Unavailable;

    /// <summary>Gets or sets the sender's character.</summary>
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets the sender's account.</summary>
    public Guid AccountId { get; set; }

    /// <summary>Gets or sets the sender's name.</summary>
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Gets or sets the category of a created listing.</summary>
    public byte Category { get; set; }

    /// <summary>Gets or sets the item tier of a created listing.</summary>
    public byte Tier { get; set; }

    /// <summary>Gets or sets the stack a creation takes into its listing.</summary>
    public ItemSlot Listed { get; set; }

    /// <summary>Gets or sets the save the world needs before it can prepare this request; nothing is held meanwhile.</summary>
    public Task? SaveFirst { get; set; }

    /// <summary>Gets or sets the world that prepared the step.</summary>
    public IPreparedStepWorld<AuctionTicket>? Origin { get; set; }

    /// <inheritdoc/>
    public HeldStep? Held { get; set; }
}
