// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Microsoft.Extensions.Caching.Memory;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>
/// Read-through <see cref="IMemoryCache"/> decorator for <see cref="IAccountStore"/>. An account is kept once, by its id;
/// the entry by name only says which id that is, so one change and one time hold for both keys (ADR-131).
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
        // A name never moves to another account, so the pointer cannot be stale; the row it leads to is kept by id.
        if (_cache.TryGetValue(("acct:u", normalizedUsername), out Guid accountId))
        {
            return await this.FindByIdAsync(accountId, ct).ConfigureAwait(false);
        }

        long epoch = Volatile.Read(ref _mutationEpoch);
        AccountRecord? record = await _inner.FindByUsernameAsync(normalizedUsername, ct).ConfigureAwait(false);
        if (record is not null)
        {
            this.Keep(record, epoch);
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
        if (record is not null)
        {
            this.Keep(record, epoch);
        }

        return record;
    }

    /// <inheritdoc />
    public async Task<AccountRecord?> FindStoredByIdAsync(Guid accountId, CancellationToken ct = default)
    {
        AccountRecord? stored = await _inner.FindStoredByIdAsync(accountId, ct).ConfigureAwait(false);

        // Something changed the row behind the cache; the next read takes it from the database.
        if (_cache.TryGetValue(("acct:id", accountId), out AccountRecord? cached) && cached != stored)
        {
            this.Evict(accountId);
        }

        return stored;
    }

    /// <inheritdoc />
    public async Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        long epoch = Volatile.Read(ref _mutationEpoch);
        bool created = await _inner.TryCreateAsync(account, ct).ConfigureAwait(false);
        if (created)
        {
            this.Keep(account, epoch);
        }

        return created;
    }

    /// <inheritdoc />
    public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default) =>
        this.ChangeAsync(accountId, () => _inner.SetBannedAsync(accountId, isBanned, ct));

    /// <inheritdoc />
    public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default) =>
        this.ChangeAsync(accountId, () => _inner.SetRoleAsync(accountId, roleId, ct));

    /// <inheritdoc />
    public Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default) =>
        this.ChangeAsync(accountId, () => _inner.TryChangePasswordAsync(accountId, expected, verifier, ct));

    /// <inheritdoc />
    public Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default) =>
        this.ChangeAsync(accountId, () => _inner.TryRenewPasswordAsync(accountId, expected, renewed, ct));

    private async Task<bool> ChangeAsync(Guid accountId, Func<Task<bool>> write)
    {
        _ = Interlocked.Increment(ref _mutationEpoch);
        try
        {
            return await write().ConfigureAwait(false);
        }
        finally
        {
            // Dropped even when refused or thrown: either way the entry can no longer be trusted.
            _ = Interlocked.Increment(ref _mutationEpoch);
            this.Evict(accountId);
        }
    }

    // Kept first and checked afterwards: a change that came in between the read and here has either raised the count,
    // so the row is dropped again, or evicts after this.
    private void Keep(AccountRecord record, long epochAtRead)
    {
        _ = _cache.Set(("acct:id", record.Id), record, s_entryOptions);
        _ = _cache.Set(("acct:u", record.NormalizedUsername), record.Id, s_entryOptions);
        if (Volatile.Read(ref _mutationEpoch) != epochAtRead)
        {
            this.Evict(record.Id);
        }
    }

    private void Evict(Guid accountId) => _cache.Remove(("acct:id", accountId));
}
