// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>Ranked guild directory page and the player's pending application tags (ADR-066).</summary>
/// <param name="Page">Zero-based page index returned by the server.</param>
/// <param name="TotalGuilds">Total matching guilds across pages.</param>
/// <param name="TotalAllGuilds">Total guilds on the server before filtering.</param>
/// <param name="Sort">Active directory sort mode.</param>
/// <param name="Entries">Guild rows on the current page.</param>
/// <param name="AppliedGuildTags">Guild tags the local player has pending applications for.</param>
public sealed record GuildDirectorySnapshot(
    ushort Page,
    ushort TotalGuilds,
    ushort TotalAllGuilds,
    GuildDirectorySort Sort,
    IReadOnlyList<GuildDirectoryEntry> Entries,
    IReadOnlyList<string> AppliedGuildTags)
{
    /// <summary>Gets the empty directory snapshot.</summary>
    public static GuildDirectorySnapshot Empty { get; } = new(0, 0, 0, GuildDirectorySort.Rank, [], []);
}
