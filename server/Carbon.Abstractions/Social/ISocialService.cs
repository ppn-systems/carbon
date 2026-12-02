// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social;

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
    /// <param name="targetName">The member or invitee (when the action has one).</param>
    /// <param name="guildName">The new guild's name (create).</param>
    /// <param name="guildTag">The new guild's tag (create).</param>
    /// <returns>A task that completes when the command was applied or refused.</returns>
    ValueTask GuildAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag);
}
