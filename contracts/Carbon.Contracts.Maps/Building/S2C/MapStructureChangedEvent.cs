// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Building.S2C;

/// <summary>
/// Pushed to every client whose area of interest contains the tile when a structure is placed, damaged,
/// toggled, marked or removed. <see cref="StructureType"/> zero means the tile is now empty.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MapStructureChangedEvent : PacketBase<MapStructureChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.MapStructureChangedEvent;

    /// <summary>World tile X.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>Structure type (<c>Carbon.Maps.Building.StructureKind</c>), zero when removed.</summary>
    [SerializeOrder(2)]
    public byte StructureType { get; set; }

    /// <summary>Door state (<c>Carbon.Maps.Building.DoorState</c>).</summary>
    [SerializeOrder(3)]
    public byte DoorState { get; set; }

    /// <summary>Whether the update was caused by damage rather than placement, repair, or toggle (ADR-067).</summary>
    [SerializeOrder(4)]
    public bool IsDamaged { get; set; }

    /// <summary>Whether the tile is marked as open to the sky (ADR-136), with a structure on it or without.</summary>
    [SerializeOrder(5)]
    public bool NoRoof { get; set; }
}
