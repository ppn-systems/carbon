// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.C2S;

/// <summary>
/// The client uses a waystone: it asks for the destinations or renames the waystone (ADR-126 D6). Answered with one
/// <see cref="ListWaystonesReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class WaystoneCommand : PacketBase<WaystoneCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.WaystoneCommand;

    /// <summary>List or rename.</summary>
    [SerializeOrder(0)]
    public WaystoneCommandKind Kind { get; set; }

    /// <summary>Tile X of the waystone used.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the waystone used.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>The new name for a rename; empty clears it and a list ignores it.</summary>
    [SerializeOrder(3)]
    public string Name { get; set; } = string.Empty;
}
