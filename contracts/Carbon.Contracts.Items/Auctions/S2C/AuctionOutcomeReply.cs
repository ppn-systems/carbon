// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.S2C;

/// <summary>
/// The reply to <see cref="CreateAuction"/> and <see cref="AuctionCommand"/>, sent once the outcome is saved; also a
/// refused query.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AuctionOutcomeReply : PacketBase<AuctionOutcomeReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.AuctionOutcomeReply;

    /// <summary>The request answered.</summary>
    [SerializeOrder(0)]
    public AuctionRequestKind Request { get; set; }

    /// <summary>The outcome.</summary>
    [SerializeOrder(1)]
    public AuctionResultCode Result { get; set; }

    /// <summary>The listing or claim.</summary>
    [SerializeOrder(2)]
    public ulong Id { get; set; }
}
