// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    /// <summary>Default upper bound on distinct accounts tracked in the in-memory eviction index.</summary>
    public const int DefaultMaxTrackedAccounts = 16_384;

    private static readonly PostEvictionDelegate s_onEvicted = OnCacheEntryEvicted;

    private readonly IRememberTokenStore _inner;
    private readonly RememberTokenIndex _index;
    private readonly Lock _mutationGate = new();
    private long _mutationEpoch;

    /// <summary>
    /// Initializes a new <see cref="CachedRememberTokenStore"/> wrapping <paramref name="inner"/>.
    /// </summary>
    public CachedRememberTokenStore(
        IRememberTokenStore inner,
        IMemoryCache cache,
        int maxTrackedAccounts = DefaultMaxTrackedAccounts)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTrackedAccounts);
        _inner = inner;
        MemoryCacheEntryOptions entryOptions = new MemoryCacheEntryOptions
        {
            Size = 1,
            SlidingExpiration = TimeSpan.FromMinutes(5),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
        }.RegisterPostEvictionCallback(s_onEvicted, this);
        _index = new RememberTokenIndex(cache, entryOptions, maxTrackedAccounts);
    }

    /// <summary>Gets the number of accounts currently tracked in the token index (diagnostics and tests).</summary>
    internal int TrackedAccountCount => _index.TrackedAccountCount;

    /// <inheritdoc />
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await _inner.InsertAsync(record, keepPerAccount, ct).ConfigureAwait(false);

        lock (_mutationGate)
        {
            // Advance epoch on every insert because keepPerAccount > 0 may still prune an older cold DB token.
            _ = Interlocked.Increment(ref _mutationEpoch);

            if (keepPerAccount <= 0)
            {
                _index.ForgetAccount(record.AccountId, record.TokenHash);
                return;
            }

            _ = Interlocked.Add(ref _mutationEpoch, _index.Track(record, keepPerAccount));
            _index.Trim(record.AccountId);
        }
    }

    /// <inheritdoc />
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        if (_index.TryGet(tokenHash, out RememberTokenRecord? cached) && cached is not null)
        {
            return cached;
        }

        long epochBefore = Interlocked.Read(ref _mutationEpoch);
        RememberTokenRecord? record = await _inner.FindAsync(tokenHash, ct).ConfigureAwait(false);
        if (record is null)
        {
            return null;
        }

        lock (_mutationGate)
        {
            if (Interlocked.Read(ref _mutationEpoch) == epochBefore)
            {
                _ = _index.Track(record, keepPerAccount: null);
                _index.Trim(record.AccountId);
            }
        }

        return record;
    }

    /// <inheritdoc />
    public Task<bool> IsStoredAsync(Bytes32 tokenHash, CancellationToken ct = default) => _inner.IsStoredAsync(tokenHash, ct);

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        bool deleted = await _inner.DeleteAsync(tokenHash, ct).ConfigureAwait(false);

        lock (_mutationGate)
        {
            _ = Interlocked.Increment(ref _mutationEpoch);
            _index.Forget(tokenHash);
        }

        return deleted;
    }

    /// <inheritdoc />
    public async Task<int> RevokeAccountAsync(Guid accountId, CancellationToken ct = default)
    {
        int removed = await _inner.RevokeAccountAsync(accountId, ct).ConfigureAwait(false);
        lock (_mutationGate)
        {
            _ = Interlocked.Increment(ref _mutationEpoch);
            _index.ForgetAccount(accountId, Bytes32.Zero);
        }

        return removed;
    }

    private static void OnCacheEntryEvicted(object key, object? value, EvictionReason reason, object? state)
    {
        if (reason is EvictionReason.Removed or EvictionReason.Replaced ||
            state is not CachedRememberTokenStore store ||
            !RememberTokenIndex.TryReadKey(key, out Bytes32 tokenHash))
        {
            return;
        }

        lock (store._mutationGate)
        {
            store._index.ForgetEvicted(tokenHash, value as RememberTokenRecord);
        }
    }
}
