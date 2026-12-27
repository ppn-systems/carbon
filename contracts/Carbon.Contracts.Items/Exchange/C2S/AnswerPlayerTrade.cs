// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Exchange.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client accepts or declines a trade request it was invited to (ADR-059). Accepting opens the trade window for both
/// players with a <see cref="PlayerTradeChangedEvent"/>; declining starts the requester's cooldown toward this player.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AnswerPlayerTrade : PacketBase<AnswerPlayerTrade>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.AnswerPlayerTrade;

    /// <summary>Network id of the player who sent the request.</summary>
    [SerializeOrder(0)]
    public ulong RequesterNetworkId { get; set; }

    /// <summary><see langword="true"/> to accept, <see langword="false"/> to decline.</summary>
    [SerializeOrder(1)]
    public bool Accept { get; set; }
}
