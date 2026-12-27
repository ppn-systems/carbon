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

    /// <summary>Friends' character names (at most <see cref="SocialLimits.MaxFriends"/>).</summary>
    [SerializeOrder(0)]
    public string[] Names { get; set; } = [];

    /// <summary>1 when the friend at the same index is online, else 0.</summary>
    [SerializeOrder(1)]
    public byte[] Online { get; set; } = [];

    /// <summary>Each friend's combat Power (SM, ADR-080).</summary>
    [SerializeOrder(2)]
    public ulong[] Powers { get; set; } = [];

    /// <summary>Each friend's class identifier byte (ADR-066).</summary>
    [SerializeOrder(3)]
    public byte[] ClassIds { get; set; } = [];

    /// <summary>Unix timestamp in seconds when each friend was last online, or 0 if unknown or currently online (ADR-066).</summary>
    [SerializeOrder(4)]
    public long[] LastOnlineUnixSeconds { get; set; } = [];
}
