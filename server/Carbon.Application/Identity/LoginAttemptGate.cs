// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.Identity;

/// <summary>
/// Admits password checks to the failure limits of <see cref="LoginRateLimiter"/>. A check counts against them while it
/// runs, so requests sent at once, over one connection or many, get no more tries than requests sent one by one. One
/// that only has to wait for a running check is not refused: it waits, so players behind one address who type the right
/// password all sign in. Thread-safe.
/// </summary>
/// <param name="limiter">The counted failures.</param>
/// <param name="time">The clock the failure windows run on.</param>
internal sealed class LoginAttemptGate(LoginRateLimiter limiter, TimeProvider time)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, int> _byAddress = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, int> _byAccount = [];
    private readonly Dictionary<(Guid Account, string Address), int> _byPair = [];
    private TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Waits for room to check a password of <paramref name="accountId"/> (<see langword="null"/> for an unknown name)
    /// from <paramref name="address"/>.
    /// </summary>
    /// <returns>
    /// The check to dispose once its failure, if any, is recorded, or <see langword="null"/> when the limits are used up.
    /// </returns>
    public async Task<IDisposable?> AdmitAsync(Guid? accountId, string? address, CancellationToken ct)
    {
        while (true)
        {
            Task finished;
            lock (_gate)
            {
                DateTimeOffset now = time.GetUtcNow();
                if (limiter.IsAddressLocked(address, now) || (accountId is Guid known && limiter.IsAccountLocked(known, address, now)))
                {
                    return null;
                }

                if (this.HasRoom(accountId, address, now))
                {
                    this.Change(accountId, address, 1);
                    return new Attempt(this, accountId, address);
                }

                finished = _finished.Task;
            }

            await finished.WaitAsync(ct).ConfigureAwait(false);
        }
    }

    private bool HasRoom(Guid? accountId, string? address, DateTimeOffset now)
    {
        if (address is not null &&
            limiter.AddressFailures(address, now) + _byAddress.GetValueOrDefault(address) >= LoginRateLimiter.MaxFailedLoginsPerAddressWindow)
        {
            return false;
        }

        return accountId is not Guid account ||
            (limiter.PairFailures(account, address, now) + _byPair.GetValueOrDefault((account, address ?? string.Empty)) <
                LoginRateLimiter.MaxFailedLoginsPerWindow &&
             limiter.AccountFailures(account, now) + _byAccount.GetValueOrDefault(account) < LoginRateLimiter.MaxFailedLoginsPerAccountWindow);
    }

    private void Change(Guid? accountId, string? address, int by)
    {
        if (address is not null)
        {
            Add(_byAddress, address, by);
        }

        if (accountId is Guid account)
        {
            Add(_byAccount, account, by);
            Add(_byPair, (account, address ?? string.Empty), by);
        }
    }

    private void Finish(Guid? accountId, string? address)
    {
        TaskCompletionSource finished;
        lock (_gate)
        {
            this.Change(accountId, address, -1);
            finished = _finished;
            _finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        finished.SetResult();
    }

    private static void Add<TKey>(Dictionary<TKey, int> running, TKey key, int by)
        where TKey : notnull
    {
        int count = running.GetValueOrDefault(key) + by;
        if (count == 0)
        {
            _ = running.Remove(key);
        }
        else
        {
            running[key] = count;
        }
    }

    private sealed class Attempt(LoginAttemptGate owner, Guid? accountId, string? address) : IDisposable
    {
        public void Dispose() => owner.Finish(accountId, address);
    }
}
