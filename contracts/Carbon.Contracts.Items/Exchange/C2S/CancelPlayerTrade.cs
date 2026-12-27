// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client cancels a trade or a request to trade (ADR-059). The new state reaches both players as a <c>PlayerTradeChangedEvent</c>; a request the
/// world could not take is answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class CancelPlayerTrade : PacketBase<CancelPlayerTrade>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.CancelPlayerTrade;

    /// <summary>The trade.</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }
}
