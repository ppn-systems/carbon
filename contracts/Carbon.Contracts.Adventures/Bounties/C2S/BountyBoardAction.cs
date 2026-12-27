// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Bounties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Adventures.Bounties.C2S;

/// <summary>
/// Client request to query, accept, claim, or abandon a daily bounty board contract (ADR-077).
/// Always answered with <see cref="BountyBoardReply"/> carrying <see cref="BountyBoardReply.Status"/>.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class BountyBoardAction : PacketBase<BountyBoardAction>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => AdventureOpCode.BountyBoardAction;

    /// <summary>Requested bounty board action.</summary>
    [SerializeOrder(0)]
    public BountyActionKind Action { get; set; }

    /// <summary>Zero-based contract slot index (<c>0..3</c>); ignored for <see cref="BountyActionKind.Query"/>.</summary>
    [SerializeOrder(1)]
    public byte SlotIndex { get; set; }

    /// <summary>World tile X of the bounty board (0 when queried remotely via HUD/command).</summary>
    [SerializeOrder(2)]
    public int TileX { get; set; }

    /// <summary>World tile Y of the bounty board (0 when queried remotely via HUD/command).</summary>
    [SerializeOrder(3)]
    public int TileY { get; set; }
}
