// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.C2S;

/// <summary>
/// Buys a listing, takes an own listing down or collects a claim (ADR-086 D7). Answered by an
/// <see cref="AuctionOutcomeReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AuctionCommand : PacketBase<AuctionCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.AuctionCommand;

    /// <summary>Buy, Cancel or Claim.</summary>
    [SerializeOrder(0)]
    public AuctionRequestKind Action { get; set; }

    /// <summary>Listing id, or claim id for Claim.</summary>
    [SerializeOrder(1)]
    public ulong Id { get; set; }

    /// <summary>For Buy: the price the player saw.</summary>
    [SerializeOrder(2)]
    public long Price { get; set; }
}
