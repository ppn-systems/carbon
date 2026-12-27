// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>
/// Friends and guilds as the client sees them (ADR-060): sends friend and guild commands and keeps the latest friend
/// list, guild and guild tags the server pushed. The server checks and answers everything (refusals arrive as chat
/// system lines).
/// </summary>
public interface ISocialSession
{
    /// <summary>Gets the latest friend list and guild.</summary>
    SocialSnapshot Snapshot { get; }

    /// <summary>Gets the guild tag of an online player, or empty.</summary>
    /// <param name="playerName">Character name.</param>
    /// <returns>The tag, or empty when the player is in no guild (or unknown).</returns>
    string GetGuildTag(string playerName);

    /// <summary>Gets the title id a player shows (ADR-108), or empty.</summary>
    string GetPlayerTitle(string playerName) => string.Empty;

    /// <summary>Sends a friend command.</summary>
    /// <param name="action">Request or remove.</param>
    /// <param name="targetName">The other player's name.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryFriend(FriendAction action, string targetName);

    /// <summary>Sends a guild command.</summary>
    /// <param name="action">What to do.</param>
    /// <param name="targetName">The member, invitee, or applicant (when the action has one).</param>
    /// <param name="guildName">The new guild's name (create).</param>
    /// <param name="guildTag">The new guild's tag (create) or target guild tag (apply / cancel).</param>
    /// <param name="notice">Guild notice / MOTD text (<see cref="GuildAction.SetNotice"/>).</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryGuild(GuildAction action, string targetName, string guildName = "", string guildTag = "", string notice = "");

    /// <summary>Requests one page of the ranked guild directory and leaderboard (ADR-066).</summary>
    /// <param name="searchQuery">Optional guild name or tag search query.</param>
    /// <param name="sort">Leaderboard/directory sort order.</param>
    /// <param name="page">Zero-based page index.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryRequestGuildDirectory(string searchQuery = "", GuildDirectorySort sort = GuildDirectorySort.Rank, ushort page = 0);

    /// <summary>Gets the guild vault (ADR-085).</summary>
    IGuildVaultSession Vault { get; }
}
