// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Friends.S2C;

/// <summary>
/// A friend came online or went offline (ADR-060). Online/offline only: a zone change is not a presence change and
/// is never sent.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FriendPresenceChangedEvent : PacketBase<FriendPresenceChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.FriendPresenceChangedEvent;

    /// <summary>The friend's character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Whether the friend is online now.</summary>
    [SerializeOrder(1)]
    public bool Online { get; set; }

    /// <summary>The friend's current combat Power (SM, ADR-080).</summary>
    [SerializeOrder(2)]
    public ulong Power { get; set; }

    /// <summary>The friend's class identifier byte (ADR-066).</summary>
    [SerializeOrder(3)]
    public byte ClassId { get; set; }

    /// <summary>Unix timestamp in seconds when the friend went offline, or 0 when online/unknown (ADR-066).</summary>
    [SerializeOrder(4)]
    public long LastOnlineUnixSeconds { get; set; }
}
