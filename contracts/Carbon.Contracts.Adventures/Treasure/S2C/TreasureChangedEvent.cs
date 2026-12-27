// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Treasure.S2C;

/// <summary>
/// Server push about the owner's own treasure hunt (ADR-088 D8): when it starts, on entering the world with one, and at
/// every dig and ending. It never carries the treasure's tile: the circle's centre is offset once by a secret roll.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class TreasureChangedEvent : PacketBase<TreasureChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.TreasureChangedEvent;

    /// <summary>What happened.</summary>
    [SerializeOrder(0)]
    public TreasureEvent Event { get; set; }

    /// <summary>Map tier; <c>0</c> without a hunt.</summary>
    [SerializeOrder(1)]
    public byte Tier { get; set; }

    /// <summary>Tile X of the circle's centre.</summary>
    [SerializeOrder(2)]
    public int CentreX { get; set; }

    /// <summary>Tile Y of the circle's centre.</summary>
    [SerializeOrder(3)]
    public int CentreY { get; set; }

    /// <summary>Radius of the circle in tiles; <c>0</c> when there is no circle to draw.</summary>
    [SerializeOrder(4)]
    public ushort RadiusTiles { get; set; }
}
