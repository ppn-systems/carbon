// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saves the pending applications to join a guild (ADR-066; table <c>guild_applications</c>).</summary>
public interface IGuildApplicationStore
{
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
}
