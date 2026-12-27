// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.S2C;

/// <summary>
/// One page of active listings (ADR-086 D8): the reply to <see cref="ListAuctions"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListAuctionsReply : PacketBase<ListAuctionsReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ListAuctionsReply;

    /// <summary>Zero-based page.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Listings matching the search.</summary>
    [SerializeOrder(1)]
    public int Total { get; set; }

    /// <summary>The listings of the page.</summary>
    [SerializeOrder(2)]
    public AuctionListingWire[] Listings { get; set; } = [];
}
