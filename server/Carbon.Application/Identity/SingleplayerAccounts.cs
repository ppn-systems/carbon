// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Identity.SignIn;

namespace Carbon.Application.Identity;

/// <summary>
/// The only account of a singleplayer world (ADR-064): signed in with the secret of this launch, and made on the first
/// sign-in.
/// </summary>
public sealed class SingleplayerAccounts
{
    private readonly IAccountStore _accounts;
    private readonly PasswordChecker _passwords;
    private readonly SingleplayerAuthOptions _singleplayer;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SingleplayerAccounts"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="passwords">Compares the launch secret.</param>
    /// <param name="singleplayer">The secret and the name of the local account.</param>
    /// <param name="time">The clock a new account is stamped with.</param>
    public SingleplayerAccounts(IAccountStore accounts, PasswordChecker passwords, SingleplayerAuthOptions singleplayer, TimeProvider time)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        _singleplayer = singleplayer ?? throw new ArgumentNullException(nameof(singleplayer));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Signs the local account in when the name is its name and the password is the launch secret.</summary>
    public async Task<AuthOutcome> SignInAsync(string username, string password, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(_singleplayer.Secret))
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        bool secretMatches = PasswordChecker.IsSecret(password, _singleplayer.Secret);
        string localUsername = _singleplayer.LocalUsername.Trim();
        bool usernameMatches = string.Equals(username.Trim(), localUsername, StringComparison.Ordinal);
        if (!secretMatches || !usernameMatches)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        string normalized = localUsername.ToUpperInvariant();
        AccountRecord? account = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (account is null)
        {
            AccountRecord createdRecord = new(
                Guid.NewGuid(),
                localUsername,
                normalized,
                _passwords.NobodysVerifier,
                _time.GetUtcNow(),
                IsBanned: false);
            _ = await _accounts.TryCreateAsync(createdRecord, ct).ConfigureAwait(false);
            account = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
            if (account is null)
            {
                return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
            }
        }

        AccountRecord? stored = await _accounts.FindStoredByIdAsync(account.Id, ct).ConfigureAwait(false);
        return stored is null
            ? new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty)
            : SignInOutcome.For(stored);
    }
}
