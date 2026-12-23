// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Keeps <see cref="CachedCharacterStore"/> right around a vault commit, which writes the character row itself: the new
/// record is cached when the commit succeeds, and the old one is dropped when the outcome is not known.
/// </summary>
public sealed class CachedGuildVaultStore : IGuildVaultStore
{
    private readonly IGuildVaultStore _inner;
    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="CachedGuildVaultStore"/> class.</summary>
    /// <param name="inner">The database store.</param>
    /// <param name="characters">The character cache to keep right.</param>
    public CachedGuildVaultStore(IGuildVaultStore inner, CachedCharacterStore characters)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <inheritdoc/>
    public Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default) => _inner.LoadAsync(guildId, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default) =>
        _inner.LoadLogAsync(guildId, limit, ct);

    /// <inheritdoc/>
    public Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default) =>
        _inner.CountWithdrawalsAsync(guildId, characterId, sinceUnixMs, ct);

    /// <inheritdoc/>
    public Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default) => _inner.HasItemsAsync(guildId, ct);

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => _inner.IsCommittedAsync(operationId, ct);

    /// <inheritdoc/>
    public async Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        bool committed = false;
        try
        {
            await _inner.CommitAsync(commit, ct).ConfigureAwait(false);
            committed = true;
        }
        finally
        {
            if (committed)
            {
                _characters.Publish([commit.Character]);
            }
            else
            {
                _characters.Evict(commit.Character);
            }
        }
    }
}
