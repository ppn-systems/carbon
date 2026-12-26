// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saves guilds with their members (ADR-060; tables <c>guilds</c>, <c>guild_members</c>).</summary>
public interface IGuildStore
{
    /// <summary>Loads every guild with its members (the server keeps them in memory).</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The guilds.</returns>
    Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default);

    /// <summary>Inserts or replaces a guild and its whole member list.</summary>
    /// <param name="guild">The guild.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when saved.</returns>
    Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default);

    /// <summary>Deletes a guild and everything that hangs on it: members, applications, vault and vault log.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when deleted.</returns>
    Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default);
}
