// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Harvesting.S2C;

/// <summary>
/// Pushed to every client whose area of interest contains the tile when a natural prop is damaged, destroyed or grows a stage.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MapPropChangedEvent : PacketBase<MapPropChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.MapPropChangedEvent;

    /// <summary>World tile X.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>Remaining durability.</summary>
    [SerializeOrder(2)]
    public float Durability { get; set; }

    /// <summary>Whether the prop is destroyed.</summary>
    [SerializeOrder(3)]
    public bool IsDestroyed { get; set; }

    /// <summary>Tree growth stage (<c>Carbon.Maps.Props.TreeGrowthStage</c>: 0 mature, 1 stump, 2 sapling, 3 young; ADR-040).</summary>
    [SerializeOrder(4)]
    public byte GrowthStage { get; set; }
}
