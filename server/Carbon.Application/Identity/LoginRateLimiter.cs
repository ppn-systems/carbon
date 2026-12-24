// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.Identity;

/// <summary>
/// Counts failed logins (per account from one address, per account and per address) and registrations (per address) in
/// fixed windows, and refuses a key once it reaches its limit until the window expires. Thread-safe; bounded by pruning
/// expired entries, then any.
/// </summary>
internal sealed class LoginRateLimiter
{
    /// <summary>
    /// Failed logins allowed per account from one address within <see cref="LoginFailureWindow"/> before that address
    /// is refused for that account. The account stays open to every other address, so knowing a name locks nobody out.
    /// </summary>
    public const int MaxFailedLoginsPerWindow = 5;

    /// <summary>
    /// Failed logins allowed per account within <see cref="LoginFailureWindow"/> across all addresses before it is
    /// locked: the ceiling on guessing one password from many addresses.
    /// </summary>
    public const int MaxFailedLoginsPerAccountWindow = 50;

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

    /// <summary>Accounts one client address may register within <see cref="RegistrationWindow"/>.</summary>
    public const int MaxRegistrationsPerAddressWindow = 5;

    /// <summary>Window over which registrations are counted.</summary>
    public static readonly TimeSpan RegistrationWindow = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, Tally> _loginFailures = new();
    private readonly ConcurrentDictionary<(Guid Account, string Address), Tally> _pairFailures = new();
    private readonly ConcurrentDictionary<string, Tally> _addressFailures = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Tally> _registrations = new(StringComparer.Ordinal);
    private readonly Lock _pruneGate = new();

    /// <summary>Gets whether <paramref name="address"/> is refused (never when it is unknown).</summary>
    public bool IsAddressLocked(string? address, DateTimeOffset now) =>
        address is not null && IsLockedOut(_addressFailures, address, MaxFailedLoginsPerAddressWindow, LoginFailureWindow, now);

    /// <summary>Gets whether the account is refused to <paramref name="address"/>; unknown addresses count as one.</summary>
    public bool IsAccountLocked(Guid accountId, string? address, DateTimeOffset now) =>
        IsLockedOut(_pairFailures, (accountId, address ?? string.Empty), MaxFailedLoginsPerWindow, LoginFailureWindow, now) ||
        IsLockedOut(_loginFailures, accountId, MaxFailedLoginsPerAccountWindow, LoginFailureWindow, now);

    /// <summary>Gets the failed logins counted against <paramref name="address"/> in the running window.</summary>
    public int AddressFailures(string address, DateTimeOffset now) => CountOf(_addressFailures, address, LoginFailureWindow, now);

    /// <summary>Gets the wrong passwords for the account from <paramref name="address"/> in the running window.</summary>
    public int PairFailures(Guid accountId, string? address, DateTimeOffset now) =>
        CountOf(_pairFailures, (accountId, address ?? string.Empty), LoginFailureWindow, now);

    /// <summary>Gets the wrong passwords for the account from every address in the running window.</summary>
    public int AccountFailures(Guid accountId, DateTimeOffset now) => CountOf(_loginFailures, accountId, LoginFailureWindow, now);

    /// <summary>Counts a failed login from <paramref name="address"/> (ignored when it is unknown).</summary>
    public void RecordAddressFailure(string? address, DateTimeOffset now)
    {
        if (address is null)
        {
            return;
        }

        _ = this.Count(_addressFailures, address, MaxTrackedAddresses, LoginFailureWindow, now);
    }

    /// <summary>Counts a wrong password for the account from <paramref name="address"/>.</summary>
    public void RecordAccountFailure(Guid accountId, string? address, DateTimeOffset now)
    {
        _ = this.Count(_pairFailures, (accountId, address ?? string.Empty), MaxTrackedAccounts, LoginFailureWindow, now);
        _ = this.Count(_loginFailures, accountId, MaxTrackedAccounts, LoginFailureWindow, now);
    }

    /// <summary>
    /// Forgets the failures of this account from <paramref name="address"/> (a successful login). The account-wide count
    /// stays, so signing in does not give other addresses a fresh set of guesses.
    /// </summary>
    public void ClearAccount(Guid accountId, string? address) => _ = _pairFailures.TryRemove((accountId, address ?? string.Empty), out _);

    /// <summary>
    /// Spends one registration of <paramref name="address"/> (unlimited when it is unknown). Counting and asking are one
    /// step, so requests sent at once cannot all pass.
    /// </summary>
    /// <returns><see langword="false"/> when the address has used up its window.</returns>
    public bool TrySpendRegistration(string? address, DateTimeOffset now) =>
        address is null || this.Count(_registrations, address, MaxTrackedAddresses, RegistrationWindow, now) <= MaxRegistrationsPerAddressWindow;

    private static bool IsLockedOut<TKey>(ConcurrentDictionary<TKey, Tally> tallies, TKey key, int limit, TimeSpan window, DateTimeOffset now)
        where TKey : notnull => CountOf(tallies, key, window, now) >= limit;

    private static int CountOf<TKey>(ConcurrentDictionary<TKey, Tally> tallies, TKey key, TimeSpan window, DateTimeOffset now)
        where TKey : notnull
    {
        if (!tallies.TryGetValue(key, out Tally entry))
        {
            return 0;
        }

        if (now - entry.WindowStart >= window)
        {
            _ = tallies.TryRemove(new KeyValuePair<TKey, Tally>(key, entry));
            return 0;
        }

        return entry.Count;
    }

    private int Count<TKey>(ConcurrentDictionary<TKey, Tally> tallies, TKey key, int maxTracked, TimeSpan window, DateTimeOffset now)
        where TKey : notnull
    {
        if (tallies.Count >= maxTracked && !tallies.ContainsKey(key))
        {
            this.Prune(tallies, maxTracked, window, now);
        }

        return tallies.AddOrUpdate(
            key,
            static (_, at) => new Tally(1, at.Now),
            static (_, current, at) => at.Now - current.WindowStart >= at.Window
                ? new Tally(1, at.Now)
                : current with { Count = current.Count + 1 },
            (Now: now, Window: window)).Count;
    }

    private void Prune<TKey>(ConcurrentDictionary<TKey, Tally> tallies, int maxTracked, TimeSpan window, DateTimeOffset now)
        where TKey : notnull
    {
        lock (_pruneGate)
        {
            if (tallies.Count < maxTracked)
            {
                return;
            }

            foreach (KeyValuePair<TKey, Tally> entry in tallies)
            {
                if (now - entry.Value.WindowStart >= window)
                {
                    _ = tallies.TryRemove(entry);
                }
            }

            int targetCount = maxTracked - Math.Max(1, maxTracked / 16);
            if (tallies.Count >= maxTracked)
            {
                foreach (KeyValuePair<TKey, Tally> entry in tallies)
                {
                    if (tallies.Count <= targetCount)
                    {
                        break;
                    }

                    _ = tallies.TryRemove(entry);
                }
            }
        }
    }

    /// <summary>A count for one key and when its window started.</summary>
    private readonly record struct Tally(int Count, DateTimeOffset WindowStart);
}
