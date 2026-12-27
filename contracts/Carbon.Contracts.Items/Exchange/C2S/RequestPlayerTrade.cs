// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Exchange.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client asks another player to trade (ADR-059). The server checks distance, combat, busy state, the request rate limit
/// and the decline cooldown, then sends the target a <see cref="PlayerTradeInvitedEvent"/> and the requester a
/// <see cref="PlayerTradeChangedEvent"/> (<c>Requested</c>, or <c>Closed</c> with the refusal).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class RequestPlayerTrade : PacketBase<RequestPlayerTrade>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.RequestPlayerTrade;

    /// <summary>Network id of the player to trade with.</summary>
    [SerializeOrder(0)]
    public ulong TargetNetworkId { get; set; }
}
