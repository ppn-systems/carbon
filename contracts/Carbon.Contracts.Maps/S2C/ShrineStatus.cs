// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.S2C;

/// <summary>
/// Server push to one player about praying (ADR-126 D13): sent on entering a world, when a prayer begins and when it
/// ends. It always lists the shrines the character used today, which the client dims.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ShrineStatus : PacketBase<ShrineStatus>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.ShrineStatus;

    /// <summary>Where the prayer stands.</summary>
    [SerializeOrder(0)]
    public ShrinePhase Phase { get; set; }

    /// <summary>Status effect id of the blessing gained; 0 unless <see cref="ShrinePhase.Blessed"/>.</summary>
    [SerializeOrder(1)]
    public ushort BlessingId { get; set; }

    /// <summary>UTC day number (days since 1970-01-01) the tiles belong to.</summary>
    [SerializeOrder(2)]
    public int Day { get; set; }

    /// <summary>Tile X of each shrine used that day.</summary>
    [SerializeOrder(3)]
    public int[] TileXs { get; set; } = [];

    /// <summary>Tile Y of each shrine used that day.</summary>
    [SerializeOrder(4)]
    public int[] TileYs { get; set; } = [];
}
