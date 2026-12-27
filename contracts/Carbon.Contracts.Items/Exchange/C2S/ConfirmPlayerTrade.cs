// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Exchange.C2S;

/// <summary>
/// Client confirms the locked offers (ADR-059). The new state reaches both players as a <c>PlayerTradeChangedEvent</c>; a request the
/// world could not take is answered with a <c>MutationResult</c>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ConfirmPlayerTrade : PacketBase<ConfirmPlayerTrade>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ConfirmPlayerTrade;

    /// <summary>The trade.</summary>
    [SerializeOrder(0)]
    public uint SessionId { get; set; }

    /// <summary>Offer revision the window showed.</summary>
    [SerializeOrder(1)]
    public uint Revision { get; set; }
}
