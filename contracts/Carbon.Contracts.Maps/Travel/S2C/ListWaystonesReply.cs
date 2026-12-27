// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Travel.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Maps.Travel.S2C;

/// <summary>
/// The answer to <see cref="WaystoneCommand"/>: where the traveller can go from the waystone used (ADR-126 D6).
/// The arrays are parallel. Travel is a <see cref="UsePortal"/> to
/// <see cref="WorldPortalTargets.WaystoneTravelPrefix"/> followed by the id.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListWaystonesReply : PacketBase<ListWaystonesReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => MapOpCode.ListWaystonesReply;

    /// <summary>Whether the command succeeded; a refused one lists nothing.</summary>
    [SerializeOrder(0)]
    public OpStatus Status { get; set; }

    /// <summary>Tile X of the waystone used.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the waystone used.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>Destination ids.</summary>
    [SerializeOrder(3)]
    public ulong[] Ids { get; set; } = [];

    /// <summary>Player-given names; empty when none.</summary>
    [SerializeOrder(4)]
    public string[] Names { get; set; } = [];

    /// <summary><see cref="WaystoneDestinationKind"/> of each.</summary>
    [SerializeOrder(5)]
    public byte[] Kinds { get; set; } = [];

    /// <summary>World of each.</summary>
    [SerializeOrder(6)]
    public string[] WorldIds { get; set; } = [];

    /// <summary>Destination tile X.</summary>
    [SerializeOrder(7)]
    public int[] TileXs { get; set; } = [];

    /// <summary>Destination tile Y.</summary>
    [SerializeOrder(8)]
    public int[] TileYs { get; set; } = [];

    /// <summary>Biome of each destination tile.</summary>
    [SerializeOrder(9)]
    public byte[] Biomes { get; set; } = [];
}
