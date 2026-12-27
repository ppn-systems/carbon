// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Shrines.S2C;

/// <summary>
/// Server push to one player about praying (ADR-126 D13): sent on entering a world, when a prayer begins and when it
/// ends, and with an empty list when the UTC day turns. It always lists the shrines the character used today, which the
/// client dims.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ShrineChangedEvent : PacketBase<ShrineChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.ShrineChangedEvent;

    /// <summary>Where the prayer stands.</summary>
    [SerializeOrder(0)]
    public ShrinePhase Phase { get; set; }

    /// <summary>Status effect id of the blessing gained; 0 unless <see cref="ShrinePhase.Blessed"/>.</summary>
    [SerializeOrder(1)]
    public ushort BlessingId { get; set; }

    /// <summary>Tile X of each shrine used today.</summary>
    [SerializeOrder(2)]
    public int[] TileXs { get; set; } = [];

    /// <summary>Tile Y of each shrine used today.</summary>
    [SerializeOrder(3)]
    public int[] TileYs { get; set; } = [];
}
