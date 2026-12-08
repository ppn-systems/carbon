// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saves friend lists and guilds (ADR-060; tables <c>friends</c>, <c>guilds</c>, <c>guild_members</c>).</summary>
public interface ISocialStore
{
    /// <summary>Loads a character's friends.</summary>
    /// <param name="characterId">Character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The friends, possibly empty.</returns>
    Task<IReadOnlyList<FriendRecord>> LoadFriendsAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Saves a friendship on both sides.</summary>
    /// <param name="a">One character.</param>
    /// <param name="b">The other character.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task AddFriendshipAsync(FriendRecord a, FriendRecord b, CancellationToken ct = default);

    /// <summary>Deletes a friendship on both sides.</summary>
    /// <param name="a">One character id.</param>
    /// <param name="b">The other character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task RemoveFriendshipAsync(Guid a, Guid b, CancellationToken ct = default);

    /// <summary>Loads every guild with its members (the server keeps them in memory).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The guilds.</returns>
    Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default);

    /// <summary>Inserts or replaces a guild and its whole member list.</summary>
    /// <param name="guild">The guild.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default);

    /// <summary>Deletes a guild and its member rows.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default);

    /// <summary>Loads every pending guild join application (ADR-066).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The pending join applications.</returns>
    Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default);

    /// <summary>Inserts or updates a pending guild join application (ADR-066).</summary>
    /// <param name="application">The application record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default);

    /// <summary>Deletes one pending guild join application (ADR-066).</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="characterId">Applicant character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default);

    /// <summary>Deletes all pending join applications submitted by a character (ADR-066).</summary>
    /// <param name="characterId">Applicant character id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default);

    /// <summary>Deletes all pending join applications belonging to a disbanded guild (ADR-066).</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task DeleteGuildApplicationsForGuildAsync(Guid guildId, CancellationToken ct = default);
}
