// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Building.C2S;

/// <summary>
/// Client places up to <see cref="MaxTiles"/> structure blueprints of one type and rotation in a drag action
/// (line or rectangle). Answered with <c>MutationResult</c>; accepted sites join the builder's queue (ADR-046).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class MapStructurePlaceBatch : PacketBase<MapStructurePlaceBatch>, IPacketStaticOpcode
{
    /// <summary>Maximum number of tiles accepted in a single batch placement packet.</summary>
    public const int MaxTiles = 32;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.StructurePlaceBatch;

    /// <summary>Anchor world tile X coordinates.</summary>
    [SerializeOrder(0)]
    public int[] TileXs { get; set; } = [];

    /// <summary>Anchor world tile Y coordinates.</summary>
    [SerializeOrder(1)]
    public int[] TileYs { get; set; } = [];

    /// <summary>Structure type (<c>Carbon.Maps.Building.StructureKind</c>).</summary>
    [SerializeOrder(2)]
    public byte StructureType { get; set; }

    /// <summary>Placement rotation (<c>Carbon.Maps.Building.Structures.StructureRotation</c>).</summary>
    [SerializeOrder(3)]
    public byte Rotation { get; set; }
}
