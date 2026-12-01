// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.S2C;

/// <summary>
/// A friend came online or went offline (ADR-060). Online/offline only: a zone change is not a presence change and
/// is never sent.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FriendPresence : PacketBase<FriendPresence>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.FriendPresence;

    /// <summary>The friend's character name.</summary>
    [SerializeOrder(0)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Whether the friend is online now.</summary>
    [SerializeOrder(1)]
    public bool Online { get; set; }
}
