// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Bounties.C2S;

/// <summary>
/// Client accepts a contract of the daily bounty board (ADR-077). Answered with one <see cref="BountyBoardReply"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class AcceptBounty : PacketBase<AcceptBounty>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.AcceptBounty;

    /// <summary>The contract's place on the board.</summary>
    [SerializeOrder(0)]
    public byte SlotIndex { get; set; }

    /// <summary>Tile X of the board used; 0 with <see cref="TileY"/> from the bounty window.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>Tile Y of the board used.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }
}
