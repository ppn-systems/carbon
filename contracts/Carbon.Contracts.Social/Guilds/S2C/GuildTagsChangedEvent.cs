// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.S2C;

/// <summary>
/// Guild tags drawn before player names (ADR-060), keyed by character name so they survive zone changes and entity
/// ids. On world entry the player gets every online tagged player (<see cref="Replace"/>); afterwards only changes
/// (a player joins, leaves or comes online in a guild; an empty tag clears one).
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class GuildTagsChangedEvent : PacketBase<GuildTagsChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildTagsChangedEvent;

    /// <summary>Whether this replaces every tag the client knows (world entry) instead of updating some.</summary>
    [SerializeOrder(0)]
    public bool Replace { get; set; }

    /// <summary>Character names.</summary>
    [SerializeOrder(1)]
    public string[] Names { get; set; } = [];

    /// <summary>The tag of the player at the same index; empty clears it.</summary>
    [SerializeOrder(2)]
    public string[] Tags { get; set; } = [];
}
