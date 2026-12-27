// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Smelting.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Smelting.C2S;

/// <summary>
/// Client opens (or closes) the window of the furnace on tile (<see cref="TileX"/>, <see cref="TileY"/>) (ADR-053).
/// Opening needs the player within station reach; the server answers with <see cref="FurnaceStatus"/> and keeps
/// sending it while the furnace changes, until the window is closed or the player leaves. A failure is a
/// <see cref="Common.MutationResult"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FurnaceOpenRequest : PacketBase<FurnaceOpenRequest>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.FurnaceOpen;

    /// <summary>World tile X of the furnace.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the furnace.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary><see langword="true"/> to open the window, <see langword="false"/> to close it.</summary>
    [SerializeOrder(2)]
    public bool Open { get; set; }
}
