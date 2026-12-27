// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Exchange.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.S2C;

/// <summary>
/// Server tells a player that someone nearby asks to trade (ADR-059). The client shows a small notice above the minimap
/// with Accept and Decline, answered with <see cref="AnswerPlayerTrade"/>; unanswered, it expires.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlayerTradeInvitedEvent : PacketBase<PlayerTradeInvitedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.PlayerTradeInvitedEvent;

    /// <summary>Network id of the requesting player.</summary>
    [SerializeOrder(0)]
    public ulong RequesterNetworkId { get; set; }

    /// <summary>Character name of the requesting player.</summary>
    [SerializeOrder(1)]
    public string RequesterName { get; set; } = string.Empty;

    /// <summary>Seconds until the request expires.</summary>
    [SerializeOrder(2)]
    public byte ExpiresInSeconds { get; set; }
}
