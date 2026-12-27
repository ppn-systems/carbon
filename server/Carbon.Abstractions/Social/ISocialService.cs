// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social;

/// <summary>
/// Friends and guilds (ADR-060): requests, invites (answered on system lines), membership changes and their
/// persistence. Every refusal goes back to the sender as a system notice, so the handlers never reply themselves.
/// Thread-safe: called from network threads.
/// </summary>
public interface ISocialService
{
    /// <summary>Runs a friend command.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="action">What to do.</param>
    /// <param name="targetName">The other player's name.</param>
    /// <returns>A task that completes when the command was applied or refused.</returns>
    ValueTask FriendAsync(ulong connectionId, FriendAction action, string? targetName);

    /// <summary>Runs a guild command.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="action">What to do.</param>
    /// <param name="targetName">The member, invitee, or applicant (when the action has one).</param>
    /// <param name="guildName">The new guild's name (create).</param>
    /// <param name="guildTag">The new guild's tag (create) or target guild tag (apply/cancel).</param>
    /// <param name="notice">Guild notice / MOTD (<see cref="GuildAction.SetNotice"/>).</param>
    /// <returns>A task that completes when the command was applied or refused.</returns>
    ValueTask GuildAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName = null, string? guildTag = null, string? notice = null);

    /// <summary>Queries one page of the ranked guild directory and leaderboard (ADR-066).</summary>
    /// <param name="connectionId">The requesting player's connection.</param>
    /// <param name="searchQuery">Optional substring matching guild name or tag.</param>
    /// <param name="sort">Leaderboard/directory ordering.</param>
    /// <param name="page">Zero-based page index.</param>
    /// <returns>A task that completes once the directory page is sent.</returns>
    ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page);

    /// <summary>Runs a guild vault command (ADR-085) and sends the reply once its outcome is known.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="request">The command as received.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask GuildVaultAsync(ulong connectionId, GuildVaultRequest request);
}
