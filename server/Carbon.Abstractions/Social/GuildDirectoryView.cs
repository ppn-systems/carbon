// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social;

/// <summary>One page of the ranked guild directory projected for outbound sending (ADR-066).</summary>
/// <param name="Page">Zero-based page index.</param>
/// <param name="TotalGuilds">Total guilds matching the query.</param>
/// <param name="TotalAllGuilds">Total guilds on the server before filtering.</param>
/// <param name="Sort">Sort applied.</param>
/// <param name="Ranks">1-based global BXH rank per entry.</param>
/// <param name="Names">Guild names.</param>
/// <param name="Tags">Guild tags.</param>
/// <param name="LeaderNames">Current leader names.</param>
/// <param name="MemberCounts">Member count per guild.</param>
/// <param name="OnlineCounts">Online count per guild.</param>
/// <param name="MaxMembers">Max capacity per guild.</param>
/// <param name="TotalPowers">Sum of member powers.</param>
/// <param name="AveragePowers">Average member power.</param>
/// <param name="CreatedUnixSeconds">Founded Unix timestamp in seconds per guild.</param>
/// <param name="Notices">Notice / MOTD per guild.</param>
/// <param name="AppliedGuildTags">Tags of guilds the requester currently has a pending application for.</param>
/// <param name="Renowns">Renown from guild wars per guild (ADR-097).</param>
public sealed record GuildDirectoryView(
    ushort Page,
    ushort TotalGuilds,
    ushort TotalAllGuilds,
    GuildDirectorySort Sort,
    ushort[] Ranks,
    string[] Names,
    string[] Tags,
    string[] LeaderNames,
    byte[] MemberCounts,
    byte[] OnlineCounts,
    byte[] MaxMembers,
    ulong[] TotalPowers,
    ulong[] AveragePowers,
    long[] CreatedUnixSeconds,
    string[] Notices,
    string[] AppliedGuildTags,
    uint[] Renowns);
