// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Chat.S2C;

/// <summary>
/// Synchronizes the player's server-persisted chat block list on world entry and after every block/unblock change (ADR-066).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class BlockedListChangedEvent : PacketBase<BlockedListChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.BlockedListChangedEvent;

    /// <summary>Character names currently blocked by the local player.</summary>
    [SerializeOrder(0)]
    public string[] Names { get; set; } = [];
}
