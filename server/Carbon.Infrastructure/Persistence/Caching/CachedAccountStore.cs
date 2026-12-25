// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Extensions.Caching.Memory;
using Nalix.Abstractions.Primitives;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Read-through <see cref="IMemoryCache"/> decorator for <see cref="IAccountStore"/>.
/// </summary>
public sealed class CachedAccountStore : IAccountStore
{
    private static readonly MemoryCacheEntryOptions s_entryOptions = new()
    {
        Size = 1,
        SlidingExpiration = TimeSpan.FromMinutes(10),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
    };

    private readonly IAccountStore _inner;
    private readonly IMemoryCache _cache;
    private long _mutationEpoch;

    /// <summary>
    /// Initializes a new <see cref="CachedAccountStore"/> wrapping <paramref name="inner"/>.
    /// </summary>
    public CachedAccountStore(IAccountStore inner, IMemoryCache cache)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(cache);
        _inner = inner;
        _cache = cache;
    }

    /// <inheritdoc />
    public async Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("acct:u", normalizedUsername), out AccountRecord? cached) && cached is not null)
        {
            return cached;
        }

        long epoch = Volatile.Read(ref _mutationEpoch);
        AccountRecord? record = await _inner.FindByUsernameAsync(normalizedUsername, ct).ConfigureAwait(false);
        if (record is not null && Volatile.Read(ref _mutationEpoch) == epoch)
        {
            this.SetEntries(record);
        }

        return record;
    }

    /// <inheritdoc />
    public async Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default)
    {
        if (_cache.TryGetValue(("acct:id", accountId), out AccountRecord? cached) && cached is not null)
        {
            return cached;
        }

        long epoch = Volatile.Read(ref _mutationEpoch);
        AccountRecord? record = await _inner.FindByIdAsync(accountId, ct).ConfigureAwait(false);
        if (record is not null && Volatile.Read(ref _mutationEpoch) == epoch)
        {
            this.SetEntries(record);
        }

        return record;
    }

    /// <inheritdoc />
    public async Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        bool created = await _inner.TryCreateAsync(account, ct).ConfigureAwait(false);
        if (created)
        {
            this.SetEntries(account);
        }

        return created;
    }

    /// <inheritdoc />
    public async Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
    {
        _ = _cache.TryGetValue(("acct:id", accountId), out AccountRecord? cached);
        _ = Interlocked.Increment(ref _mutationEpoch);
        bool updated = await _inner.SetBannedAsync(accountId, isBanned, ct).ConfigureAwait(false);
        if (updated)
        {
            _ = Interlocked.Increment(ref _mutationEpoch);
            this.EvictEntries(accountId, cached);
        }

        return updated;
    }

    /// <inheritdoc />
    public async Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
    {
        _ = _cache.TryGetValue(("acct:id", accountId), out AccountRecord? cached);
        _ = Interlocked.Increment(ref _mutationEpoch);
        bool updated = await _inner.SetRoleAsync(accountId, roleId, ct).ConfigureAwait(false);
        if (updated)
        {
            _ = Interlocked.Increment(ref _mutationEpoch);
            this.EvictEntries(accountId, cached);
        }

        return updated;
    }

    /// <inheritdoc />
    public async Task<bool> TryChangePasswordAsync(Guid accountId, byte[] expectedSalt, Bytes32 hash, byte[] salt, CancellationToken ct = default)
    {
        // The name is needed to drop the entry a sign-in reads, which may outlive the one kept by id.
        AccountRecord? existing = await _inner.FindByIdAsync(accountId, ct).ConfigureAwait(false);
        _ = Interlocked.Increment(ref _mutationEpoch);
        bool updated = await _inner.TryChangePasswordAsync(accountId, expectedSalt, hash, salt, ct).ConfigureAwait(false);

        // Dropped even when refused: a salt that no longer matches means the entry is stale.
        _ = Interlocked.Increment(ref _mutationEpoch);
        this.EvictEntries(accountId, existing);
        return updated;
    }

    private void SetEntries(AccountRecord record)
    {
        _ = _cache.Set(("acct:u", record.NormalizedUsername), record, s_entryOptions);
        _ = _cache.Set(("acct:id", record.Id), record, s_entryOptions);
    }

    private void EvictEntries(Guid accountId, AccountRecord? existing)
    {
        _cache.Remove(("acct:id", accountId));
        if (existing is not null)
        {
            _cache.Remove(("acct:u", existing.NormalizedUsername));
        }
    }
}
