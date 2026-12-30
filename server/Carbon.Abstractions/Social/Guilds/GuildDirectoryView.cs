// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>One page of the ranked guild directory projected for outbound sending (ADR-066).</summary>
/// <param name="Page">Zero-based page index.</param>
/// <param name="TotalGuilds">Total guilds matching the query.</param>
/// <param name="TotalAllGuilds">Total guilds on the server before filtering.</param>
/// <param name="Sort">Sort applied.</param>
/// <param name="Guilds">The guilds of the page.</param>
/// <param name="AppliedGuildTags">Tags of guilds the requester currently has a pending application for.</param>
public sealed record GuildDirectoryView(
    ushort Page,
    ushort TotalGuilds,
    ushort TotalAllGuilds,
    GuildDirectorySort Sort,
    GuildListingWire[] Guilds,
    string[] AppliedGuildTags);
