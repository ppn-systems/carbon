// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.S2C;

/// <summary>
/// The recipient's listings and claim box, and the house terms (ADR-086 D3, D4, D6). Sent after a query and after
/// every change.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class OwnAuctionsReply : PacketBase<OwnAuctionsReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.OwnAuctionsReply;

    /// <summary>Listing fee.</summary>
    [SerializeOrder(0)]
    public byte FeePercent { get; set; }

    /// <summary>Tax on a sale.</summary>
    [SerializeOrder(1)]
    public byte TaxPercent { get; set; }

    /// <summary>Lowest listing fee.</summary>
    [SerializeOrder(2)]
    public long MinFee { get; set; }

    /// <summary>Lowest price.</summary>
    [SerializeOrder(3)]
    public long MinPrice { get; set; }

    /// <summary>Highest price.</summary>
    [SerializeOrder(4)]
    public long MaxPrice { get; set; }

    /// <summary>Listings one character may have.</summary>
    [SerializeOrder(5)]
    public byte MaxListings { get; set; }

    /// <summary>The recipient's listings.</summary>
    [SerializeOrder(6)]
    public OwnListingWire[] Listings { get; set; } = [];

    /// <summary>The recipient's claim box.</summary>
    [SerializeOrder(7)]
    public AuctionClaimWire[] Claims { get; set; } = [];
}
