// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Auctions.C2S;

/// <summary>
/// Puts a whole bag stack up for sale (ADR-086 D5). Answered by an <see cref="AuctionOutcomeReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CreateAuction : PacketBase<CreateAuction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CreateAuction;

    /// <summary>Source bag slot.</summary>
    [SerializeOrder(0)]
    public ushort BagSlot { get; set; }

    /// <summary>Item the player saw there.</summary>
    [SerializeOrder(1)]
    public ushort ExpectedItemId { get; set; }

    /// <summary>Quantity the player saw there.</summary>
    [SerializeOrder(2)]
    public int ExpectedQuantity { get; set; }

    /// <summary>Price of the whole stack.</summary>
    [SerializeOrder(3)]
    public long Price { get; set; }
}
