// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Traders.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Traders.C2S;

/// <summary>
/// Client asks to trade with a nearby trader NPC. The server answers with <see cref="TraderStockChangedEvent"/>, or with a
/// <see cref="Common.MutationResultEvent"/> failure when the trader is unknown or out of reach (ADR-025).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class OpenTrader : PacketBase<OpenTrader>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.OpenTrader;

    /// <summary>Network id of the trader NPC.</summary>
    [SerializeOrder(0)]
    public ulong TraderNetworkId { get; set; }
}
