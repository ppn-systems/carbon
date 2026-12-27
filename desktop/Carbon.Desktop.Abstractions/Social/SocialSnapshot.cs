// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>
/// The friend list, guild, blocked list, guild directory, and incoming applications as the server last pushed them
/// (ADR-060, ADR-066), immutable so the UI thread can read safely while the network thread builds the next snapshot.
/// </summary>
/// <param name="Revision">Changes whenever anything in the snapshot changes.</param>
/// <param name="Friends">Friends.</param>
/// <param name="GuildName">Guild name; empty when in no guild.</param>
/// <param name="GuildTag">Guild tag; empty when in no guild.</param>
/// <param name="MyRank">The player's rank.</param>
/// <param name="Members">Guild members.</param>
/// <param name="CreateCostGold">Gold it costs to found a guild.</param>
/// <param name="GuildCreatedUnixSeconds">Unix timestamp in seconds when the guild was founded.</param>
/// <param name="GuildNotice">Guild notice / MOTD text.</param>
/// <param name="GuildLeaderboardRank">1-based global BXH rank, or <c>0</c>.</param>
/// <param name="GuildTotalPower">Sum of member powers.</param>
/// <param name="GuildApplications">Pending join applications (officers and leader).</param>
/// <param name="BlockedPlayers">Server-synced blocked player names.</param>
/// <param name="Directory">Latest guild directory / leaderboard page.</param>
public sealed record SocialSnapshot(
    int Revision,
    IReadOnlyList<FriendEntry> Friends,
    string GuildName,
    string GuildTag,
    GuildRank MyRank,
    IReadOnlyList<GuildMemberEntry> Members,
    uint CreateCostGold,
    long GuildCreatedUnixSeconds = 0L,
    string GuildNotice = "",
    ushort GuildLeaderboardRank = 0,
    ulong GuildTotalPower = 0UL,
    IReadOnlyList<GuildApplicationEntry>? GuildApplications = null,
    IReadOnlyList<string>? BlockedPlayers = null,
    GuildDirectorySnapshot? Directory = null)
{
    /// <summary>Gets the empty snapshot (before the server pushed anything).</summary>
    public static SocialSnapshot Empty { get; } = new(
        0,
        [],
        string.Empty,
        string.Empty,
        GuildRank.None,
        [],
        0U,
        0L,
        string.Empty,
        0,
        0UL,
        [],
        [],
        GuildDirectorySnapshot.Empty);

    /// <summary>Gets the non-null pending applications list.</summary>
    public IReadOnlyList<GuildApplicationEntry> ApplicationsOrEmpty => this.GuildApplications ?? [];

    /// <summary>Gets the non-null blocked players list.</summary>
    public IReadOnlyList<string> BlockedPlayersOrEmpty => this.BlockedPlayers ?? [];

    /// <summary>Gets the non-null directory snapshot.</summary>
    public GuildDirectorySnapshot DirectoryOrEmpty => this.Directory ?? GuildDirectorySnapshot.Empty;

    /// <summary>Gets whether the player is in a guild.</summary>
    public bool InGuild => this.GuildName.Length > 0;

    /// <summary>Gets how many friends are online.</summary>
    public int FriendsOnline
    {
        get
        {
            int count = 0;
            for (int i = 0; i < this.Friends.Count; i++)
            {
                count += this.Friends[i].Online ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Gets whether <paramref name="name"/> is a friend.</summary>
    /// <param name="name">Character name.</param>
    /// <returns><see langword="true"/> when on the friend list.</returns>
    public bool IsFriend(string name)
    {
        for (int i = 0; i < this.Friends.Count; i++)
        {
            if (string.Equals(this.Friends[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets whether the player already has a pending join application for <paramref name="guildTag"/>.</summary>
    /// <param name="guildTag">Guild tag.</param>
    /// <returns><see langword="true"/> when applied.</returns>
    public bool HasAppliedTo(string guildTag)
    {
        if (string.IsNullOrEmpty(guildTag))
        {
            return false;
        }

        IReadOnlyList<string> tags = this.DirectoryOrEmpty.AppliedGuildTags;
        for (int i = 0; i < tags.Count; i++)
        {
            if (string.Equals(tags[i], guildTag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
