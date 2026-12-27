// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Abstractions.Social;

/// <summary>
/// Friends and guilds (ADR-060): requests, invites (answered on system lines), membership changes and their
/// persistence. Every refusal goes back to the sender as a system notice, so the handlers never reply themselves.
/// Thread-safe: called from network threads.
/// </summary>
public interface ISocialService
{
    /// <summary>Gets what is asked about friends.</summary>
    IFriendService Friends { get; }

    /// <summary>Gets founding and the officers' tasks.</summary>
    IGuildService Guilds { get; }

    /// <summary>Gets the changes of membership and rank.</summary>
    IGuildMembershipService Membership { get; }

    /// <summary>Gets the applications to join.</summary>
    IGuildApplicationService Applications { get; }

    /// <summary>Queries one page of the ranked guild directory and leaderboard (ADR-066).</summary>
    /// <param name="connectionId">The requesting player's connection.</param>
    /// <param name="searchQuery">Optional substring matching guild name or tag.</param>
    /// <param name="sort">Leaderboard/directory ordering.</param>
    /// <param name="page">Zero-based page index.</param>
    /// <returns>A task that completes once the directory page is sent.</returns>
    ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page);

    /// <summary>Runs a guild vault operation (ADR-085) and sends the reply once its outcome is known.</summary>
    /// <param name="connectionId">The sender's connection.</param>
    /// <param name="request">The operation asked for.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    ValueTask GuildVaultAsync(ulong connectionId, GuildVaultRequest request);
}
