// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Friends.S2C;

/// <summary>
/// The player's whole friend list with each friend's online state (ADR-060), sent on world entry and after every change
/// to the list. Presence only: a friend's world, zone or position is never sent (owner decision).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FriendListChangedEvent : PacketBase<FriendListChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.FriendListChangedEvent;

    /// <summary>The friends.</summary>
    [SerializeOrder(0)]
    public FriendWire[] Friends { get; set; } = [];
}
