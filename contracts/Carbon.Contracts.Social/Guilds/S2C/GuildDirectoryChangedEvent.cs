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
public sealed partial class GuildDirectoryChangedEvent : PacketBase<GuildDirectoryChangedEvent>, IPacketStaticOpcode
{
    /// <inheritdoc/>
    public static ushort StaticOpCode => SocialOpCode.GuildDirectoryChangedEvent;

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

    /// <summary>1-based global BXH leaderboard rank for each guild entry.</summary>
    [SerializeOrder(4)]
    public ushort[] Ranks { get; set; } = [];

    /// <summary>Guild names.</summary>
    [SerializeOrder(5)]
    public string[] Names { get; set; } = [];

    /// <summary>Guild tags (2-4 uppercase ASCII characters).</summary>
    [SerializeOrder(6)]
    public string[] Tags { get; set; } = [];

    /// <summary>Current leader character names.</summary>
    [SerializeOrder(7)]
    public string[] LeaderNames { get; set; } = [];

    /// <summary>Total members currently in each guild.</summary>
    [SerializeOrder(8)]
    public byte[] MemberCounts { get; set; } = [];

    /// <summary>Currently online members in each guild.</summary>
    [SerializeOrder(9)]
    public byte[] OnlineCounts { get; set; } = [];

    /// <summary>Member capacity of each guild.</summary>
    [SerializeOrder(10)]
    public byte[] MaxMembers { get; set; } = [];

    /// <summary>Sum of member combat Power (guild leaderboard power, ADR-080).</summary>
    [SerializeOrder(11)]
    public ulong[] TotalPowers { get; set; } = [];

    /// <summary>Average member combat Power (ADR-080).</summary>
    [SerializeOrder(12)]
    public ulong[] AveragePowers { get; set; } = [];

    /// <summary>Unix timestamp in seconds when each guild was founded.</summary>
    [SerializeOrder(13)]
    public long[] CreatedUnixSeconds { get; set; } = [];

    /// <summary>Guild notice / MOTD text per entry.</summary>
    [SerializeOrder(14)]
    public string[] Notices { get; set; } = [];

    /// <summary>Tags of guilds for which the requester currently has a pending join application.</summary>
    [SerializeOrder(15)]
    public string[] AppliedGuildTags { get; set; } = [];

    /// <summary>Renown from guild wars per guild (ADR-097).</summary>
    [SerializeOrder(16)]
    public uint[] Renowns { get; set; } = [];
}
