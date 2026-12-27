// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Maps.Building;

/// <summary>Anchor tile of one structure a client places.</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class StructureTileWire
{
    /// <summary>World tile X.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>Makes an empty row for the serializer to fill.</summary>
    public static StructureTileWire Create() => new();
}
