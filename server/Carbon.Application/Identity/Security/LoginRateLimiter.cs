// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Identity;

namespace Carbon.Application.Identity.Security;

/// <summary>
/// Counts failed logins (per account from one address, per account and per address) and registrations (per address) in
/// fixed windows, and refuses a key once it reaches its limit until the window expires. Thread-safe; bounded by pruning
/// expired entries, then any.
/// </summary>
public sealed class LoginRateLimiter(int maxRegistrationsPerAddress = RegistrationLimits.DefaultPerAddress)
{
    private readonly int _maxRegistrationsPerAddress = maxRegistrationsPerAddress >= 0
        ? maxRegistrationsPerAddress
        : throw new ArgumentOutOfRangeException(nameof(maxRegistrationsPerAddress), maxRegistrationsPerAddress, "0 sets no limit; less is not a limit.");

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

    /// <summary>
    /// Password changes and sign-outs of other devices one account may try within <see cref="PasswordTryWindow"/>, right
    /// or wrong (ADR-127 D3).
    /// </summary>
    public const int MaxPasswordTriesPerWindow = 5;

    /// <summary>Upper bound on tracked client addresses; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAddresses = 50_000;

    /// <summary>Upper bound on tracked account failure windows; expired entries are pruned when it is exceeded.</summary>
    public const int MaxTrackedAccounts = 50_000;

    /// <summary>Window over which failed logins are counted; a locked account unlocks when it expires.</summary>
    public static readonly TimeSpan LoginFailureWindow = TimeSpan.FromMinutes(5);

    /// <summary>Window over which password tries are counted, from the first of them.</summary>
    public static readonly TimeSpan PasswordTryWindow = TimeSpan.FromMinutes(15);

    /// <summary>Window over which registrations are counted.</summary>
    public static readonly TimeSpan RegistrationWindow = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<Guid, Tally> _loginFailures = new();
    private readonly ConcurrentDictionary<(Guid Account, string Address), Tally> _pairFailures = new();
    private readonly ConcurrentDictionary<string, Tally> _addressFailures = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, Tally> _passwordTries = new();
    private readonly ConcurrentDictionary<string, Tally> _registrations = new(StringComparer.Ordinal);
    private readonly Lock _pruneGate = new();

    /// <summary>
    /// Gets whether <paramref name="address"/> is refused (never when it is unknown). <paramref name="running"/> are its
    /// password checks still running, which count like failures.
    /// </summary>
    public bool IsAddressLocked(string? address, DateTimeOffset now, int running = 0) =>
        address is not null && IsLockedOut(_addressFailures, address, MaxFailedLoginsPerAddressWindow, now, running);

    /// <summary>
    /// Gets whether the account is refused to <paramref name="address"/>; unknown addresses count as one. The running
    /// checks, of this account from that address and from every address, count like failures.
    /// </summary>
    public bool IsAccountLocked(
        Guid accountId, string? address, DateTimeOffset now, int runningFromAddress = 0, int runningForAccount = 0) =>
        IsLockedOut(_pairFailures, (accountId, address ?? string.Empty), MaxFailedLoginsPerWindow, now, runningFromAddress) ||
        IsLockedOut(_loginFailures, accountId, MaxFailedLoginsPerAccountWindow, now, runningForAccount);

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

    /// <summary>Spends one password try of the account; <see langword="false"/> when its window has none left.</summary>
    public bool TrySpendPasswordTry(Guid accountId, DateTimeOffset now) =>
        this.Count(_passwordTries, accountId, MaxTrackedAccounts, PasswordTryWindow, now) <= MaxPasswordTriesPerWindow;

    /// <summary>
    /// Spends one registration of <paramref name="address"/> (unlimited when it is unknown or the limit is 0). Counting
    /// and asking are one step, so requests sent at once cannot all pass.
    /// </summary>
    /// <returns><see langword="false"/> when the address has used up its window.</returns>
    public bool TrySpendRegistration(string? address, DateTimeOffset now) =>
        address is null || _maxRegistrationsPerAddress == 0 ||
        this.Count(_registrations, address, MaxTrackedAddresses, RegistrationWindow, now) <= _maxRegistrationsPerAddress;

    private static bool IsLockedOut<TKey>(ConcurrentDictionary<TKey, Tally> tallies, TKey key, int limit, DateTimeOffset now, int running)
        where TKey : notnull
    {
        if (!tallies.TryGetValue(key, out Tally entry))
        {
            return running >= limit;
        }

        if (now - entry.WindowStart >= LoginFailureWindow)
        {
            _ = tallies.TryRemove(new KeyValuePair<TKey, Tally>(key, entry));
            return running >= limit;
        }

        return entry.Count + running >= limit;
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
