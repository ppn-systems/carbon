// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Parties.S2C;

/// <summary>
/// A party member in the receiver's world pinged a tile (ADR-122 D4). Sent to the members of the sender's party who are
/// in that world and have not blocked the sender.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class PartyPingedEvent : PacketBase<PartyPingedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.PartyPingedEvent;

    /// <summary>The character who pinged.</summary>
    [SerializeOrder(0)]
    public string SenderName { get; set; } = string.Empty;

    /// <summary>Tile X.</summary>
    [SerializeOrder(1)]
    public int TileX { get; set; }

    /// <summary>Tile Y.</summary>
    [SerializeOrder(2)]
    public int TileY { get; set; }

    /// <summary>What the ping says.</summary>
    [SerializeOrder(3)]
    public PartyPingKind Kind { get; set; }
}
