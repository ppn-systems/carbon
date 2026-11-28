// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.C2S;

/// <summary>
/// Opcode <c>0x110B</c>. Client marks or clears a tile as a RimWorld-style no-roof zone (ADR-046 D1).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MapRoofToggle : PacketBase<MapRoofToggle>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.RoofToggle;

    /// <summary>World tile X coordinate.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y coordinate.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary><see langword="true"/> to mark the tile as open sky (no roof); <see langword="false"/> to clear the override.</summary>
    [SerializeOrder(2)]
    public bool NoRoof { get; set; }
}
