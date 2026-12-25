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
    /// <summary>Default upper bound on distinct accounts tracked in the in-memory eviction index.</summary>
    public const int DefaultMaxTrackedAccounts = 16_384;

    private static readonly PostEvictionDelegate s_onEvicted = OnCacheEntryEvicted;

    private readonly IRememberTokenStore _inner;
    private readonly IMemoryCache _cache;
    private readonly int _maxTrackedAccounts;
    private readonly MemoryCacheEntryOptions _entryOptions;
    private readonly Lock _mutationGate = new();
    private readonly ConcurrentDictionary<Guid, AccountTokens> _accountTokens = new();
    private readonly ConcurrentDictionary<Bytes32, Guid> _tokenToAccount = new();
    private readonly ConcurrentQueue<Guid> _trackedAccountOrder = new();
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
        _cache = cache;
        _maxTrackedAccounts = maxTrackedAccounts;
        _entryOptions = new MemoryCacheEntryOptions
        {
            Size = 1,
            SlidingExpiration = TimeSpan.FromMinutes(5),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
        }.RegisterPostEvictionCallback(s_onEvicted, this);
    }

    /// <summary>Gets the number of accounts currently tracked in the token index (diagnostics and tests).</summary>
    internal int TrackedAccountCount => _accountTokens.Count;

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
                this.ClearAccountTokensLocked(record.AccountId, record.TokenHash);
                return;
            }

            this.TrackTokenLocked(record, keepPerAccount);
            this.TrimTrackedAccountsLocked(record.AccountId);
        }
    }

    /// <inheritdoc />
    public async Task<RememberTokenRecord?> FindAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("rtok", tokenHash), out RememberTokenRecord? cached) && cached is not null)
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
                this.TrackTokenLocked(record, keepPerAccount: null);
                this.TrimTrackedAccountsLocked(record.AccountId);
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
            bool hasAccount = _tokenToAccount.TryRemove(tokenHash, out Guid accountId);
            if (!hasAccount &&
                _cache.TryGetValue(("rtok", tokenHash), out RememberTokenRecord? cached) &&
                cached is not null)
            {
                accountId = cached.AccountId;
                hasAccount = true;
            }

            _cache.Remove(("rtok", tokenHash));
            if (hasAccount)
            {
                this.RemoveHashFromAccountBucketLocked(accountId, tokenHash, onlyIfNotCached: false);
            }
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
            this.ClearAccountTokensLocked(accountId, Bytes32.Zero);
        }

        return removed;
    }

    private void TrackTokenLocked(RememberTokenRecord record, int? keepPerAccount)
    {
        while (true)
        {
            AccountTokens bucket = this.GetOrAddBucket(record.AccountId, out bool added);
            if (added)
            {
                _trackedAccountOrder.Enqueue(record.AccountId);
            }

            lock (bucket.Gate)
            {
                if (bucket.IsRetired)
                {
                    continue;
                }

                if (keepPerAccount is int limit)
                {
                    _ = bucket.Hashes.Remove(record.TokenHash);
                    bucket.Hashes.Add(record.TokenHash);
                    while (bucket.Hashes.Count > limit)
                    {
                        Bytes32 evictedHash = bucket.Hashes[0];
                        bucket.Hashes.RemoveAt(0);
                        _ = Interlocked.Increment(ref _mutationEpoch);
                        _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(evictedHash, record.AccountId));
                        _cache.Remove(("rtok", evictedHash));
                    }
                }
                else if (!bucket.Hashes.Contains(record.TokenHash))
                {
                    bucket.Hashes.Add(record.TokenHash);
                }

                _tokenToAccount[record.TokenHash] = record.AccountId;
                _ = _cache.Set(("rtok", record.TokenHash), record, _entryOptions);
                break;
            }
        }
    }

    private AccountTokens GetOrAddBucket(Guid accountId, out bool added)
    {
        while (true)
        {
            if (_accountTokens.TryGetValue(accountId, out AccountTokens? existing))
            {
                added = false;
                return existing;
            }

            AccountTokens created = new();
            if (_accountTokens.TryAdd(accountId, created))
            {
                added = true;
                return created;
            }
        }
    }

    private void ClearAccountTokensLocked(Guid accountId, Bytes32 extraHash)
    {
        _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(extraHash, accountId));
        _cache.Remove(("rtok", extraHash));

        if (!_accountTokens.TryGetValue(accountId, out AccountTokens? bucket))
        {
            return;
        }

        lock (bucket.Gate)
        {
            if (bucket.IsRetired)
            {
                return;
            }

            for (int i = 0; i < bucket.Hashes.Count; i++)
            {
                Bytes32 hash = bucket.Hashes[i];
                _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(hash, accountId));
                _cache.Remove(("rtok", hash));
            }

            bucket.Hashes.Clear();
            bucket.IsRetired = true;
            _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(accountId, bucket));
        }
    }

    private void RemoveHashFromAccountBucketLocked(Guid accountId, Bytes32 tokenHash, bool onlyIfNotCached)
    {
        if (!_accountTokens.TryGetValue(accountId, out AccountTokens? bucket))
        {
            return;
        }

        lock (bucket.Gate)
        {
            if (bucket.IsRetired)
            {
                return;
            }

            if (onlyIfNotCached && _cache.TryGetValue(("rtok", tokenHash), out _))
            {
                return;
            }

            _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(tokenHash, accountId));
            _ = bucket.Hashes.Remove(tokenHash);
            if (bucket.Hashes.Count == 0)
            {
                bucket.IsRetired = true;
                _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(accountId, bucket));
            }
        }
    }

    private void TrimTrackedAccountsLocked(Guid protectedAccountId)
    {
        while (_trackedAccountOrder.TryPeek(out Guid head) &&
               !_accountTokens.ContainsKey(head))
        {
            _ = _trackedAccountOrder.TryDequeue(out _);
        }

        bool requeuedProtected = false;
        while (_accountTokens.Count > _maxTrackedAccounts &&
               _trackedAccountOrder.TryDequeue(out Guid oldestAccountId))
        {
            if (!_accountTokens.TryGetValue(oldestAccountId, out AccountTokens? bucket))
            {
                continue;
            }

            if (oldestAccountId == protectedAccountId && _accountTokens.Count > 1)
            {
                if (!requeuedProtected)
                {
                    _trackedAccountOrder.Enqueue(oldestAccountId);
                    requeuedProtected = true;
                    continue;
                }

                if (_trackedAccountOrder.IsEmpty)
                {
                    _trackedAccountOrder.Enqueue(oldestAccountId);
                    break;
                }

                continue;
            }

            lock (bucket.Gate)
            {
                if (bucket.IsRetired)
                {
                    continue;
                }

                for (int i = 0; i < bucket.Hashes.Count; i++)
                {
                    Bytes32 hash = bucket.Hashes[i];
                    _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(hash, oldestAccountId));
                    _cache.Remove(("rtok", hash));
                }

                bucket.Hashes.Clear();
                bucket.IsRetired = true;
                _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(oldestAccountId, bucket));
            }
        }
    }

    private static void OnCacheEntryEvicted(object key, object? value, EvictionReason reason, object? state)
    {
        if (reason is EvictionReason.Removed or EvictionReason.Replaced ||
            state is not CachedRememberTokenStore store ||
            key is not ValueTuple<string, Bytes32> tuple ||
            !string.Equals(tuple.Item1, "rtok", StringComparison.Ordinal))
        {
            return;
        }

        Bytes32 tokenHash = tuple.Item2;
        lock (store._mutationGate)
        {
            Guid accountId;
            if (value is RememberTokenRecord record)
            {
                accountId = record.AccountId;
            }
            else if (!store._tokenToAccount.TryGetValue(tokenHash, out accountId))
            {
                return;
            }

            store.RemoveHashFromAccountBucketLocked(accountId, tokenHash, onlyIfNotCached: true);
        }
    }

    private sealed class AccountTokens
    {
        public readonly Lock Gate = new();
        public readonly List<Bytes32> Hashes = [];
        public bool IsRetired;
    }
}
