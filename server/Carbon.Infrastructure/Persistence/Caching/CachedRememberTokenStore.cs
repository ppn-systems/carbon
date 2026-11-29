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
    private readonly ConcurrentDictionary<Guid, AccountTokens> _accountTokens = new();
    private readonly ConcurrentDictionary<Bytes32, Guid> _tokenToAccount = new();
    private readonly ConcurrentQueue<Guid> _trackedAccountOrder = new();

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
    }

    /// <summary>Gets the number of accounts currently tracked in the token index (diagnostics and tests).</summary>
    internal int TrackedAccountCount => _accountTokens.Count;

    /// <inheritdoc />
    public async Task InsertAsync(RememberTokenRecord record, int keepPerAccount, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        await _inner.InsertAsync(record, keepPerAccount, ct).ConfigureAwait(false);

        if (keepPerAccount <= 0)
        {
            this.ClearAccountTokens(record.AccountId, record.TokenHash);
            return;
        }

        while (true)
        {
            AccountTokens bucket = this.GetOrAddBucket(record.AccountId, out bool added);
            if (added)
            {
                _trackedAccountOrder.Enqueue(record.AccountId);
            }

            lock (bucket.Gate)
            {
                if (bucket.Retired)
                {
                    continue;
                }

                _ = bucket.Hashes.Remove(record.TokenHash);
                bucket.Hashes.Add(record.TokenHash);
                _tokenToAccount[record.TokenHash] = record.AccountId;

                while (bucket.Hashes.Count > keepPerAccount)
                {
                    Bytes32 evictedHash = bucket.Hashes[0];
                    bucket.Hashes.RemoveAt(0);
                    _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(evictedHash, record.AccountId));
                    _cache.Remove(("rtok", evictedHash));
                }

                _ = _cache.Set(("rtok", record.TokenHash), record, this.CreateEntryOptions());
                break;
            }
        }

        this.TrimTrackedAccountsIfNeeded(record.AccountId);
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
            _ = _cache.Set(("rtok", record.TokenHash), record, this.CreateEntryOptions());
        }

        return record;
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(Bytes32 tokenHash, CancellationToken ct = default)
    {
        bool deleted = await _inner.DeleteAsync(tokenHash, ct).ConfigureAwait(false);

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
            this.RemoveHashFromAccountBucket(accountId, tokenHash, onlyIfNotCached: false);
        }

        return deleted;
    }

    private MemoryCacheEntryOptions CreateEntryOptions() =>
        new MemoryCacheEntryOptions
        {
            Size = 1,
            SlidingExpiration = TimeSpan.FromMinutes(5),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
        }.RegisterPostEvictionCallback(s_onEvicted, this);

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

    private void ClearAccountTokens(Guid accountId, Bytes32 extraHash)
    {
        _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(extraHash, accountId));
        _cache.Remove(("rtok", extraHash));

        if (!_accountTokens.TryGetValue(accountId, out AccountTokens? bucket))
        {
            return;
        }

        lock (bucket.Gate)
        {
            if (bucket.Retired)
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
            bucket.Retired = true;
            _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(accountId, bucket));
        }
    }

    private void RemoveHashFromAccountBucket(Guid accountId, Bytes32 tokenHash, bool onlyIfNotCached)
    {
        if (!_accountTokens.TryGetValue(accountId, out AccountTokens? bucket))
        {
            return;
        }

        lock (bucket.Gate)
        {
            if (bucket.Retired)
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
                bucket.Retired = true;
                _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(accountId, bucket));
            }
        }
    }

    private void TrimTrackedAccountsIfNeeded(Guid protectedAccountId)
    {
        while (_trackedAccountOrder.Count > _maxTrackedAccounts &&
               _trackedAccountOrder.TryPeek(out Guid head) &&
               !_accountTokens.ContainsKey(head))
        {
            _ = _trackedAccountOrder.TryDequeue(out _);
        }

        int attempts = 0;
        int maxAttempts = _maxTrackedAccounts + 1;
        while (_accountTokens.Count > _maxTrackedAccounts &&
               attempts++ < maxAttempts &&
               _trackedAccountOrder.TryDequeue(out Guid oldestAccountId))
        {
            if (oldestAccountId == protectedAccountId && _accountTokens.Count > 1)
            {
                _trackedAccountOrder.Enqueue(oldestAccountId);
                continue;
            }

            if (!_accountTokens.TryGetValue(oldestAccountId, out AccountTokens? bucket))
            {
                continue;
            }

            lock (bucket.Gate)
            {
                if (bucket.Retired)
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
                bucket.Retired = true;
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
        Guid accountId;
        if (value is RememberTokenRecord record)
        {
            accountId = record.AccountId;
        }
        else if (!store._tokenToAccount.TryGetValue(tokenHash, out accountId))
        {
            return;
        }

        store.RemoveHashFromAccountBucket(accountId, tokenHash, onlyIfNotCached: true);
    }

    private sealed class AccountTokens
    {
        public readonly Lock Gate = new();
        public readonly List<Bytes32> Hashes = [];
        public bool Retired;
    }
}
