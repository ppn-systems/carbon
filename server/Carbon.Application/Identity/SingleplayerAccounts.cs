// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Guests;
using Carbon.Application.Identity.Passwords;
using Carbon.Contracts.Identity.SignIn;

namespace Carbon.Application.Identity;

/// <summary>
/// The owner's account of a local world (ADR-064, ADR-203 D3): signed in only from the machine itself with the secret of
/// this launch, and made on the first sign-in. It also says whether others may sign in the ordinary way.
/// </summary>
public sealed class SingleplayerAccounts
{
    private readonly AccountStore _accounts;
    private readonly PasswordChecker _passwords;
    private readonly IWorldDoor _door;
    private readonly string? _secret;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="SingleplayerAccounts"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="passwords">Compares the launch secret.</param>
    /// <param name="door">The door of this server.</param>
    /// <param name="secret">The secret of this launch of a local world; <see langword="null"/> on a public server.</param>
    /// <param name="time">The clock a new account is stamped with.</param>
    public SingleplayerAccounts(AccountStore accounts, PasswordChecker passwords, IWorldDoor door, string? secret, TimeProvider time)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        _door = door ?? throw new ArgumentNullException(nameof(door));
        _secret = secret;
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Gets whether an account other than the owner's may sign in now: always on a public server.</summary>
    public bool AdmitsGuests => _door.AdmitsGuests;

    /// <summary>Gets whether <paramref name="username"/> names the owner's account, which only this class signs in.</summary>
    public bool Claims(string? username) => _door.IsOwnerName(username);

    /// <summary>Signs the owner in from the machine itself when the password is the launch secret.</summary>
    public async Task<AuthOutcome> SignInAsync(string username, string password, string? clientAddress, CancellationToken ct)
    {
        if (!_door.IsOwnMachine(clientAddress) || !this.Claims(username) || string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(_secret))
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        string localUsername = WorldDoor.LocalOwnerName;
        if (!PasswordChecker.IsSecret(password, _secret))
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
