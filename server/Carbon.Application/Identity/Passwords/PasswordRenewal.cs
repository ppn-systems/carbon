// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Application.Data.Stores.Identity;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Identity.Passwords;

/// <summary>
/// Hashes a password again once a sign-in showed that its stored cost is below today's setting (ADR-131). It runs beside
/// the sign-in, which does not wait for it, once at a time for an account.
/// </summary>
public sealed class PasswordRenewal
{
    private readonly AccountStore _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly PasswordHashGate _hashGate;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<Guid, byte> _running = new();

    /// <summary>Initializes a new instance of the <see cref="PasswordRenewal"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="hasher">The password hasher.</param>
    /// <param name="hashGate">The gate every password hash runs behind.</param>
    /// <param name="logger">Log of a password that could not be hashed again (ADR-131).</param>
    public PasswordRenewal(AccountStore accounts, IPasswordHasher hasher, PasswordHashGate hashGate, ILogger logger)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _hashGate = hashGate ?? throw new ArgumentNullException(nameof(hashGate));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Starts the renewal and returns at once; the request it came from may end before it does.</summary>
    /// <param name="accountId">The account that signed in.</param>
    /// <param name="password">The password that was just found right.</param>
    /// <param name="checkedVerifier">What it was found right against; the write happens only while this is still stored.</param>
    public void Start(Guid accountId, string password, PasswordVerifier checkedVerifier)
    {
        if (_running.TryAdd(accountId, 0))
        {
            _ = Task.Run(() => this.RenewAsync(accountId, password, checkedVerifier));
        }
    }

    private async Task RenewAsync(Guid accountId, string password, PasswordVerifier checkedVerifier)
    {
        try
        {
            PasswordVerifier renewed = await _hashGate.RunAsync(() => _hasher.Hash(password), CancellationToken.None).ConfigureAwait(false);
            _ = await _accounts.TryRenewPasswordAsync(accountId, checkedVerifier, renewed, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The old value still opens the account, so the next sign-in tries again.
            _logger.LogError(ex, "[Account] password_renewal_failed AccountId={AccountId}", accountId);
        }
        finally
        {
            _ = _running.TryRemove(accountId, out _);
        }
    }
}
