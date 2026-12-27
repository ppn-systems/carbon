// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.LuckyWheel.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.LuckyWheel.C2S;

/// <summary>
/// Client requests spinning the Fortune Teller's Lucky Wheel (<c>1x</c> or <c>10x</c>; ADR-082).
/// The request carries only the Fortune Teller's network ID and the requested spin count; ticket costs, prize weights,
/// and roll entropy stay strictly on the server (ADR-026). Answered with <see cref="LuckyWheelSpinResult"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class LuckyWheelSpinRequest : PacketBase<LuckyWheelSpinRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.LuckyWheelSpinRequest;

    /// <summary>Network ID of the nearby Fortune Teller NPC (<c>NpcCapabilities.LuckyWheel</c>).</summary>
    [SerializeOrder(0)]
    public ulong NpcNetworkId { get; set; }

    /// <summary>Requested spin batch size (<c>1</c> or <c>multiSpinCount</c>, typically <c>10</c>).</summary>
    [SerializeOrder(1)]
    public byte SpinCount { get; set; }
}
