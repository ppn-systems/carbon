// Copyright (c) 2026 PPN Systems. All rights reserved.

using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Social.Guilds.S2C;

/// <summary>
/// Ranked guild directory and leaderboard page synced to a player, together with the requester's pending application tags (ADR-066).
/// Privacy rule: never carries guild member locations, worlds, zones, or coordinates.
/// </summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class ListGuildsReply : PacketBase<ListGuildsReply>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.ListGuildsReply;

    /// <summary>Zero-based page index returned by the server.</summary>
    [SerializeOrder(0)]
    public ushort Page { get; set; }

    /// <summary>Total guilds matching the query across all pages.</summary>
    [SerializeOrder(1)]
    public ushort TotalGuilds { get; set; }

    /// <summary>Total existing guilds on the server before search filtering.</summary>
    [SerializeOrder(2)]
    public ushort TotalAllGuilds { get; set; }

    /// <summary>Sort mode applied to the entries.</summary>
    [SerializeOrder(3)]
    public GuildDirectorySort Sort { get; set; }

    /// <summary>The guilds of the page.</summary>
    [SerializeOrder(4)]
    public GuildListingWire[] Guilds { get; set; } = [];

    /// <summary>Tags of guilds for which the requester currently has a pending join application.</summary>
    [SerializeOrder(5)]
    public string[] AppliedGuildTags { get; set; } = [];
}
