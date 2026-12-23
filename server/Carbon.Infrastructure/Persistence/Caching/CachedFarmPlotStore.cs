// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>Keeps <see cref="CachedCharacterStore"/> right around a farm commit, which writes character rows itself.</summary>
public sealed class CachedFarmPlotStore : IFarmPlotStore
{
    private readonly IFarmPlotStore _inner;
    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="CachedFarmPlotStore"/> class.</summary>
    /// <param name="inner">The database store.</param>
    /// <param name="characters">The character cache to keep right.</param>
    public CachedFarmPlotStore(IFarmPlotStore inner, CachedCharacterStore characters)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<FarmPlotRecord>> LoadAsync(string worldId, CancellationToken ct = default) =>
        _inner.LoadAsync(worldId, ct);

    /// <inheritdoc/>
    public async Task CommitAsync(FarmCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        bool done = false;
        try
        {
            await _inner.CommitAsync(commit, ct).ConfigureAwait(false);
            done = true;
        }
        finally
        {
            if (done)
            {
                _characters.Publish(commit.Characters);
            }
            else
            {
                for (int i = 0; i < commit.Characters.Count; i++)
                {
                    _characters.Evict(commit.Characters[i]);
                }
            }
        }
    }
}
