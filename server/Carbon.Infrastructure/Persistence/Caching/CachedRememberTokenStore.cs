// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Caching.Memory;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Read-through <see cref="IMemoryCache"/> decorator for <see cref="IRememberTokenStore"/>.
/// </summary>
public sealed class CachedRememberTokenStore : IRememberTokenStore
{
    private static readonly MemoryCacheEntryOptions s_entryOptions = new()
    {
        Size = 1,
        SlidingExpiration = TimeSpan.FromMinutes(5),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
    };

    private readonly IRememberTokenStore _inner;
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<Guid, Queue<Bytes32>> _accountTokens = new();
    private readonly Lock _tokenIndexLock = new();

    /// <summary>
    /// Initializes a new <see cref="CachedRememberTokenStore"/> wrapping <paramref name="inner"/>.
    /// </summary>
    public CachedRememberTokenStore(IRememberTokenStore inner, IMemoryCache cache)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(cache);
        _inner = inner;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await _inner.InsertAsync(record, keepPerAccount, ct).ConfigureAwait(false);

        Queue<Bytes32> queue = _accountTokens.GetOrAdd(record.AccountId, static _ => new Queue<Bytes32>());
        lock (_tokenIndexLock)
        {
            if (keepPerAccount <= 0)
            {
                while (queue.TryDequeue(out Bytes32 evictedHash))
                {
                    _cache.Remove(("rtok", evictedHash));
                }

                _cache.Remove(("rtok", record.TokenHash));
                return;
            }

            queue.Enqueue(record.TokenHash);
            while (queue.Count > keepPerAccount && queue.TryDequeue(out Bytes32 evictedHash))
            {
                _cache.Remove(("rtok", evictedHash));
            }
        }

        _ = _cache.Set(("rtok", record.TokenHash), record, s_entryOptions);
    }

    /// <inheritdoc />
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("rtok", tokenHash), out RememberTokenRecord? cached) && cached is not null)
        {
            return cached;
        }

        RememberTokenRecord? record = await _inner.FindAsync(tokenHash, ct).ConfigureAwait(false);
        if (record is not null)
        {
            _ = _cache.Set(("rtok", record.TokenHash), record, s_entryOptions);
        }

        return record;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        bool deleted = await _inner.DeleteAsync(tokenHash, ct).ConfigureAwait(false);
        _cache.Remove(("rtok", tokenHash));
        return deleted;
    }
}
