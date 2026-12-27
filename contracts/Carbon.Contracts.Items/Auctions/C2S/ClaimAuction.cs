// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.C2S;

/// <summary>
/// Client takes what an entry of its claim box holds (ADR-086). Answered with one <see cref="AuctionOutcomeReply"/> once it is saved.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ClaimAuction : PacketBase<ClaimAuction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ClaimAuction;

    /// <summary>The claim.</summary>
    [SerializeOrder(0)]
    public ulong ClaimId { get; set; }
}
