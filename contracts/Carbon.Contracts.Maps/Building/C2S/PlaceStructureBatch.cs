// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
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
public sealed partial class PlaceStructureBatch : PacketBase<PlaceStructureBatch>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Most tiles one batch places.</summary>
    public const int MaxTiles = 32;

    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.PlaceStructureBatch;

    /// <summary>Anchor tiles, in the order they are placed.</summary>
    [SerializeOrder(0)]
    public StructureTileWire[] Tiles { get; set; } = [];

    /// <summary>Structure type (<c>Carbon.Maps.Building.StructureKind</c>).</summary>
    [SerializeOrder(1)]
    public byte StructureType { get; set; }

    /// <summary>Placement rotation (<c>Carbon.Maps.Building.Structures.StructureRotation</c>).</summary>
    [SerializeOrder(2)]
    public byte Rotation { get; set; }

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Rows(this.Tiles, MaxTiles);
        failureReason = fits ? null : "PlaceStructureBatch is out of its bounds.";
        return fits;
    }
}
