// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.C2S;

/// <summary>
/// The player points at a tile for their party (ADR-122 D4). Not answered: the party, the sender included, receives a
/// <see cref="PartyPingShown"/>, and a ping the server drops is not told.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PartyPing : PacketBase<PartyPing>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PartyPing;

    /// <summary>Tile X in the sender's world.</summary>
    [SerializeOrder(0)]
    public int TileX { get; set; }

    /// <summary>Tile Y in the sender's world.</summary>
    [SerializeOrder(1)]
    public int TileY { get; set; }

    /// <summary>What the ping says.</summary>
    [SerializeOrder(2)]
    public PartyPingKind Kind { get; set; }
}
