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

    /// <summary>The friend as they are now.</summary>
    [SerializeOrder(0)]
    public FriendWire Friend { get; set; }
}
