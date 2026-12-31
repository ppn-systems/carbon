// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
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

    /// <summary>Gets what is asked of the vault.</summary>
    IGuildVaultService Vault { get; }

    /// <summary>Queries one page of the ranked guild directory and leaderboard (ADR-066).</summary>
    /// <param name="connectionId">The requesting player's connection.</param>
    /// <param name="searchQuery">Optional substring matching guild name or tag.</param>
    /// <param name="sort">Leaderboard/directory ordering.</param>
    /// <param name="page">Zero-based page index.</param>
    /// <returns>A task that completes once the directory page is sent.</returns>
    ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page);
}
