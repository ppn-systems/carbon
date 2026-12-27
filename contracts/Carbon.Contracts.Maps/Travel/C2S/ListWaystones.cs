// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.C2S;

/// <summary>
/// The client uses a waystone and asks where it leads (ADR-126 D6). Answered with one <see cref="ListWaystonesReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListWaystones : PacketBase<ListWaystones>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.ListWaystones;

    /// <summary>Tile X of the waystone used.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the waystone used.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }
}
