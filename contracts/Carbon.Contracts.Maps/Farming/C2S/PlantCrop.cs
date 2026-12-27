// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Farming.C2S;

/// <summary>
/// Client sows the held seed on a tilled plot (ADR-103). Answered with a <c>MutationResult</c>; the plot's new state is pushed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PlantCrop : PacketBase<PlantCrop>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.PlantCrop;

    /// <summary>Tile X of the plot.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the plot.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }
}
