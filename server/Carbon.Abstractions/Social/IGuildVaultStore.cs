// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Social;

/// <summary>Saves guild vaults (ADR-085 D10; migration <c>0034_guild_vault</c>).</summary>
public interface IGuildVaultStore
{
    /// <summary>Loads a guild's level, gold and slots.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The vault; a new guild has level 1, no gold and no items.</returns>
    Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default);

    /// <summary>Loads the newest log lines, newest first.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="limit">Most lines to return.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lines.</returns>
    Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default);

    /// <summary>Counts a character's withdrawals from this guild since a moment.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="characterId">Character id.</param>
    /// <param name="sinceUnixMs">Start of the window.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The count.</returns>
    Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default);

    /// <summary>Gets whether the vault holds any item.</summary>
    /// <param name="guildId">Guild id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when at least one slot is occupied.</returns>
    Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default);

    /// <summary>Writes the character, the vault and the log line in one transaction: all or nothing.</summary>
    /// <param name="commit">The change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the transaction committed.</returns>
    Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default);

    /// <summary>Gets whether the operation's transaction committed.</summary>
    /// <param name="operationId">The id of the commit.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when its log line is saved.</returns>
    Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default);
}
