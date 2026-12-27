// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Friends.C2S;

/// <summary>
/// Asks an online player to be friends, or removes a friend (ADR-060). The server answers with system notices and a
/// fresh <see cref="FriendListChangedEvent"/> when the list changed.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class FriendCommand : PacketBase<FriendCommand>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.FriendCommand;

    /// <summary>What to do.</summary>
    [SerializeOrder(0)]
    public FriendAction Action { get; set; }

    /// <summary>The other player's character name.</summary>
    [SerializeOrder(1)]
    public string TargetName { get; set; } = string.Empty;
}
