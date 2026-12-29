// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Caching.Memory;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// The remember tokens held in memory and the account each belongs to, so that an account's tokens can be dropped together and
/// the number of accounts stays bounded. Every change is made under the gate of the store that owns it.
/// </summary>
/// <param name="cache">Where the records are.</param>
/// <param name="entryOptions">How long a record is kept, and who is told that it left.</param>
/// <param name="maxTrackedAccounts">The most accounts tracked at once.</param>
internal sealed class RememberTokenIndex(IMemoryCache cache, MemoryCacheEntryOptions entryOptions, int maxTrackedAccounts)
{
    private const string KeyKind = "rtok";

    private readonly ConcurrentDictionary<Guid, AccountTokens> _accountTokens = new();
    private readonly ConcurrentDictionary<Bytes32, Guid> _tokenToAccount = new();
    private readonly ConcurrentQueue<Guid> _trackedAccountOrder = new();

    /// <summary>Gets the number of accounts tracked.</summary>
    public int TrackedAccountCount => _accountTokens.Count;

    /// <summary>Gets the token hash a cache key names, when the key is a remember token's.</summary>
    public static bool TryReadKey(object key, out Bytes32 tokenHash)
    {
        if (key is ValueTuple<string, Bytes32> tuple && string.Equals(tuple.Item1, KeyKind, StringComparison.Ordinal))
        {
            tokenHash = tuple.Item2;
            return true;
        }

        tokenHash = default;
        return false;
    }

    /// <summary>Gets the cached record of a token.</summary>
    public bool TryGet(Bytes32 tokenHash, out RememberTokenRecord? record) => cache.TryGetValue((KeyKind, tokenHash), out record);

    /// <summary>Caches a record under its account.</summary>
    /// <param name="record">The record.</param>
    /// <param name="keepPerAccount">For a new token, how many the account keeps; <see langword="null"/> for one that was read.</param>
    /// <returns>The number of the account's older tokens that were dropped to keep the limit.</returns>
    public int Track(RememberTokenRecord record, int? keepPerAccount)
    {
        int dropped = 0;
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
                        dropped++;
                        this.Drop(record.AccountId, evictedHash);
                    }
                }
                else if (!bucket.Hashes.Contains(record.TokenHash))
                {
                    bucket.Hashes.Add(record.TokenHash);
                }

                _tokenToAccount[record.TokenHash] = record.AccountId;
                _ = cache.Set((KeyKind, record.TokenHash), record, entryOptions);
                return dropped;
            }
        }
    }

    /// <summary>Forgets a token that was deleted.</summary>
    public void Forget(Bytes32 tokenHash)
    {
        bool hasAccount = _tokenToAccount.TryRemove(tokenHash, out Guid accountId);
        if (!hasAccount && this.TryGet(tokenHash, out RememberTokenRecord? cached) && cached is not null)
        {
            accountId = cached.AccountId;
            hasAccount = true;
        }

        cache.Remove((KeyKind, tokenHash));
        if (hasAccount)
        {
            this.RemoveHashFromBucket(accountId, tokenHash, onlyIfNotCached: false);
        }
    }

    /// <summary>Forgets a token whose record left the cache by itself, unless it has been cached again since.</summary>
    /// <param name="tokenHash">The token.</param>
    /// <param name="record">The record that left, when the cache still has it to give.</param>
    public void ForgetEvicted(Bytes32 tokenHash, RememberTokenRecord? record)
    {
        Guid accountId;
        if (record is not null)
        {
            accountId = record.AccountId;
        }
        else if (!_tokenToAccount.TryGetValue(tokenHash, out accountId))
        {
            return;
        }

        this.RemoveHashFromBucket(accountId, tokenHash, onlyIfNotCached: true);
    }

    /// <summary>Forgets every token of an account.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="extraHash">One more token of the account to drop, tracked or not.</param>
    public void ForgetAccount(Guid accountId, Bytes32 extraHash)
    {
        this.Drop(accountId, extraHash);

        if (!_accountTokens.TryGetValue(accountId, out AccountTokens? bucket))
        {
            return;
        }

        lock (bucket.Gate)
        {
            if (!bucket.IsRetired)
            {
                this.Retire(accountId, bucket);
            }
        }
    }

    /// <summary>Forgets the accounts tracked longest until no more than the limit are left.</summary>
    /// <param name="protectedAccountId">The account just used, kept while there is another to forget.</param>
    public void Trim(Guid protectedAccountId)
    {
        while (_trackedAccountOrder.TryPeek(out Guid head) &&
               !_accountTokens.ContainsKey(head))
        {
            _ = _trackedAccountOrder.TryDequeue(out _);
        }

        bool requeuedProtected = false;
        while (_accountTokens.Count > maxTrackedAccounts &&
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
                if (!bucket.IsRetired)
                {
                    this.Retire(oldestAccountId, bucket);
                }
            }
        }
    }

    /// <summary>Drops an account's bucket with every token in it. Call with the bucket's gate held.</summary>
    private void Retire(Guid accountId, AccountTokens bucket)
    {
        for (int i = 0; i < bucket.Hashes.Count; i++)
        {
            this.Drop(accountId, bucket.Hashes[i]);
        }

        bucket.Hashes.Clear();
        bucket.IsRetired = true;
        _ = _accountTokens.TryRemove(new KeyValuePair<Guid, AccountTokens>(accountId, bucket));
    }

    private void Drop(Guid accountId, Bytes32 tokenHash)
    {
        _ = _tokenToAccount.TryRemove(new KeyValuePair<Bytes32, Guid>(tokenHash, accountId));
        cache.Remove((KeyKind, tokenHash));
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

    private void RemoveHashFromBucket(Guid accountId, Bytes32 tokenHash, bool onlyIfNotCached)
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

            if (onlyIfNotCached && cache.TryGetValue((KeyKind, tokenHash), out _))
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

    private sealed class AccountTokens
    {
        public readonly Lock Gate = new();
        public readonly List<Bytes32> Hashes = [];
        public bool IsRetired;
    }
}
