// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Treasure.C2S;

/// <summary>
/// The client digs where it stands, or gives its hunt up (ADR-088 D1, D4). Answered with a <c>MutationResultEvent</c>; an
/// accepted request also pushes <see cref="TreasureChangedEvent"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TreasureDig : PacketBase<TreasureDig>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TreasureDig;

    /// <summary>Dig or give up.</summary>
    [SerializeOrder(0)]
    public TreasureAction Action { get; set; }
}
