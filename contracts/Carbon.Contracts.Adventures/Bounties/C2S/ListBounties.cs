// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Bounties.C2S;

/// <summary>
/// Client asks for the daily bounty board (ADR-077). Answered with one <see cref="BountyBoardReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListBounties : PacketBase<ListBounties>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.ListBounties;

    /// <summary>Tile X of the board used; 0 with <see cref="TileY"/> from the bounty window.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the board used.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }
}
