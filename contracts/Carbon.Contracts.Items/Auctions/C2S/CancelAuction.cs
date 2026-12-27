// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.C2S;

/// <summary>
/// Client takes its own listing back (ADR-086). Answered with one <see cref="AuctionOutcomeReply"/> once it is saved.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CancelAuction : PacketBase<CancelAuction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CancelAuction;

    /// <summary>The listing.</summary>
    [SerializeOrder(0)]
    public ulong ListingId { get; set; }
}
