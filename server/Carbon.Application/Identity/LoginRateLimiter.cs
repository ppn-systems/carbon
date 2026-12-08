// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.Identity;

/// <summary>
/// Counts failed logins per account and per client address in fixed windows, and refuses a key once it reaches its
/// limit until the window expires. Thread-safe; bounded by pruning expired (then oldest) entries.
/// </summary>
internal sealed class LoginRateLimiter
{
    /// <summary>Failed logins allowed per account within <see cref="LoginFailureWindow"/> before it is locked.</summary>
    public const int MaxFailedLoginsPerWindow = 5;

    /// <summary>
    /// Failed logins allowed per client address within <see cref="LoginFailureWindow"/>, across all usernames, before
    /// that address is refused. Higher than the per-account limit so players behind one NAT are not locked out together.
    /// </summary>
    public const int MaxFailedLoginsPerAddressWindow = 20;

    /// <summary>Upper bound on tracked client addresses; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAddresses = 50_000;

    /// <summary>Upper bound on tracked account failure windows; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAccounts = 50_000;

    /// <summary>Window over which failed logins are counted; a locked account unlocks when it expires.</summary>
    public static readonly TimeSpan LoginFailureWindow = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<Guid, LoginFailures> _loginFailures = new();
    private readonly ConcurrentDictionary<string, LoginFailures> _addressFailures = new(StringComparer.Ordinal);
    private readonly Lock _failurePruneGate = new();

    /// <summary>Gets whether <paramref name="address"/> is refused (never when it is unknown).</summary>
    public bool IsAddressLocked(string? address, DateTimeOffset now) =>
        address is not null && IsLockedOut(_addressFailures, address, MaxFailedLoginsPerAddressWindow, now);

    /// <summary>Gets whether the account is locked.</summary>
    public bool IsAccountLocked(Guid accountId, DateTimeOffset now) =>
        IsLockedOut(_loginFailures, accountId, MaxFailedLoginsPerWindow, now);

    /// <summary>Counts a failed login from <paramref name="address"/> (ignored when it is unknown).</summary>
    public void RecordAddressFailure(string? address, DateTimeOffset now)
    {
        if (address is null)
        {
            return;
        }

        this.RecordBoundedFailure(_addressFailures, address, MaxTrackedAddresses, now);
    }

    /// <summary>Counts a wrong password for the account.</summary>
    public void RecordAccountFailure(Guid accountId, DateTimeOffset now) =>
        this.RecordBoundedFailure(_loginFailures, accountId, MaxTrackedAccounts, now);

    /// <summary>Forgets the account's failures (a successful login).</summary>
    public void ClearAccount(Guid accountId) => _ = _loginFailures.TryRemove(accountId, out _);

    private static bool IsLockedOut<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, TKey key, int limit, DateTimeOffset now)
        where TKey : notnull
    {
        if (!failures.TryGetValue(key, out LoginFailures entry))
        {
            return false;
        }

        if (now - entry.WindowStart >= LoginFailureWindow)
        {
            _ = failures.TryRemove(new KeyValuePair<TKey, LoginFailures>(key, entry));
            return false;
        }

        return entry.Count >= limit;
    }

    private void RecordBoundedFailure<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, TKey key, int maxTracked, DateTimeOffset now)
        where TKey : notnull
    {
        if (failures.Count >= maxTracked && !failures.ContainsKey(key))
        {
            this.PruneFailures(failures, maxTracked, now);
        }

        _ = failures.AddOrUpdate(
            key,
            static (_, at) => new LoginFailures(1, at),
            static (_, current, at) => at - current.WindowStart >= LoginFailureWindow
                ? new LoginFailures(1, at)
                : current with { Count = current.Count + 1 },
            now);
    }

    private void PruneFailures<TKey>(ConcurrentDictionary<TKey, LoginFailures> failures, int maxTracked, DateTimeOffset now)
        where TKey : notnull
    {
        lock (_failurePruneGate)
        {
            if (failures.Count < maxTracked)
            {
                return;
            }

            foreach (KeyValuePair<TKey, LoginFailures> entry in failures)
            {
                if (now - entry.Value.WindowStart >= LoginFailureWindow)
                {
                    _ = failures.TryRemove(entry);
                }
            }

            int targetCount = maxTracked - Math.Max(1, maxTracked / 16);
            if (failures.Count >= maxTracked)
            {
                foreach (KeyValuePair<TKey, LoginFailures> entry in failures)
                {
                    if (failures.Count <= targetCount)
                    {
                        break;
                    }

                    _ = failures.TryRemove(entry);
                }
            }
        }
    }

    /// <summary>Failed-login count for one key and when its counting window started.</summary>
    private readonly record struct LoginFailures(int Count, DateTimeOffset WindowStart);
}
