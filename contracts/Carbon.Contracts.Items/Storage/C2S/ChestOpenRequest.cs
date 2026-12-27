// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Storage.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Storage.C2S;

/// <summary>
/// Client opens (or closes) the window of the storage chest on tile (<see cref="TileX"/>, <see cref="TileY"/>) (ADR-072).
/// Opening needs the player within station reach (and with build permission for player-owned chests); the server
/// answers with <see cref="ChestStatus"/> and pushes updates while other viewers change it. A failure is a
/// <see cref="Common.MutationResult"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ChestOpenRequest : PacketBase<ChestOpenRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.ChestOpen;

    /// <summary>World tile X of the chest.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the chest.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary><see langword="true"/> to open the window, <see langword="false"/> to close it.</summary>
    [SerializeOrder(2)]
    public bool Open { get; set; }
}
