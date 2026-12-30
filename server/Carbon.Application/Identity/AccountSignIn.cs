// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Passwords;
using Carbon.Application.Identity.Security;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.SignIn;
using Nalix.Abstractions.Primitives;

namespace Carbon.Application.Identity;

/// <summary>
/// Signs an account in by password or by remembered token. A password is refused by the limits first, then by the ban,
/// and only then hashed (ADR-127, ADR-131).
/// </summary>
public sealed class AccountSignIn : IAccountSignIn
{
    private readonly AccountStore _accounts;
    private readonly PasswordChecker _passwords;
    private readonly LoginAttemptGate _attempts;
    private readonly RememberTokenIssuer _rememberTokens;
    private readonly PasswordRenewal _renewal;
    private readonly SingleplayerAccounts _localAccount;
    private readonly ShutdownDoors _doors;
    private readonly KickedAccounts _kicked;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="AccountSignIn"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="passwords">Compares the typed password.</param>
    /// <param name="attempts">The sign-in throttle, shared with <see cref="PasswordChangeService"/>.</param>
    /// <param name="rememberTokens">Signs in by a remembered token.</param>
    /// <param name="renewal">Hashes a password again when its stored cost is old.</param>
    /// <param name="localAccount">The owner's account of a local world, and whether others may come (ADR-203).</param>
    /// <param name="doors">The doors a stopping server closes; while closed, nobody new signs in.</param>
    /// <param name="kicked">The accounts <c>/kick</c> keeps out; neither a password nor a token signs them in.</param>
    /// <param name="time">The clock the failure windows run on.</param>
    public AccountSignIn(
        AccountStore accounts,
        PasswordChecker passwords,
        LoginAttemptGate attempts,
        RememberTokenIssuer rememberTokens,
        PasswordRenewal renewal,
        SingleplayerAccounts localAccount,
        ShutdownDoors doors,
        KickedAccounts kicked,
        TimeProvider time)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));
        _rememberTokens = rememberTokens ?? throw new ArgumentNullException(nameof(rememberTokens));
        _renewal = renewal ?? throw new ArgumentNullException(nameof(renewal));
        _localAccount = localAccount ?? throw new ArgumentNullException(nameof(localAccount));
        _doors = doors ?? throw new ArgumentNullException(nameof(doors));
        _kicked = kicked ?? throw new ArgumentNullException(nameof(kicked));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <inheritdoc/>
    public async Task<AuthOutcome> LoginAsync(string username, string password, ushort protocolVersion, string? clientAddress, CancellationToken ct = default)
    {
        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (_doors.IsClosed)
        {
            return new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty);
        }

        if (_localAccount.Claims(username))
        {
            return await this.SignInOwnerAsync(username, password, clientAddress, ct).ConfigureAwait(false);
        }

        if (!_localAccount.AdmitsGuests)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || password.Length > PasswordRules.MaxLength)
        {
            return new AuthOutcome(AuthStatus.InvalidInput, Guid.Empty);
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        LoginRateLimiter throttle = _attempts.Limiter;
        if (throttle.IsAddressLocked(address, now))
        {
            // Rejected before the lookup and the hash: an address spraying usernames costs the server nothing.
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        string normalized = username.Trim().ToUpperInvariant();
        AccountRecord? existing = await _accounts.FindByUsernameAsync(normalized, ct).ConfigureAwait(false);
        if (existing is null)
        {
            using IDisposable? guess = await _attempts.AdmitAsync(accountId: null, address, ct).ConfigureAwait(false);
            if (guess is null)
            {
                return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
            }

            await _passwords.CheckAgainstNobodyAsync(password, ct).ConfigureAwait(false);
            throttle.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (existing.IsBanned)
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        // Refused before hashing, so brute force past the limit costs the server nothing.
        using IDisposable? attempt = await _attempts.AdmitAsync(existing.Id, address, ct).ConfigureAwait(false);
        if (attempt is null)
        {
            return new AuthOutcome(AuthStatus.Locked, Guid.Empty);
        }

        PasswordVerifier checkedVerifier = existing.PasswordVerifier;
        PasswordCheck check = await _passwords.CheckAsync(password, checkedVerifier, ct).ConfigureAwait(false);

        // The password may have been changed while this one was being hashed (ADR-127 D5), and the value may only have
        // been renewed by another sign-in (ADR-131): a value that changed is checked again.
        AccountRecord? current = check == PasswordCheck.Wrong
            ? null
            : await _accounts.FindStoredByIdAsync(existing.Id, ct).ConfigureAwait(false);
        if (current is not null && !current.PasswordVerifier.Equals(checkedVerifier))
        {
            checkedVerifier = current.PasswordVerifier;
            check = await _passwords.CheckAsync(password, checkedVerifier, ct).ConfigureAwait(false);
        }

        if (check == PasswordCheck.Wrong)
        {
            throttle.RecordAccountFailure(existing.Id, address, now);
            throttle.RecordAddressFailure(address, now);
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (current is null)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        throttle.ClearAccount(existing.Id, address);
        AuthOutcome outcome = this.RefuseKicked(SignInOutcome.For(current));
        if (check == PasswordCheck.RightButCheap && outcome.Status == AuthStatus.Ok)
        {
            _renewal.Start(current.Id, password, checkedVerifier);
        }

        return outcome;
    }

    /// <inheritdoc/>
    public async Task<AuthOutcome> LoginWithRememberTokenAsync(Bytes32 token, ushort protocolVersion, CancellationToken ct = default)
    {
        if (!_localAccount.AdmitsGuests)
        {
            return new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty);
        }

        if (protocolVersion != WireProtocol.Version)
        {
            return new AuthOutcome(AuthStatus.ProtocolMismatch, Guid.Empty);
        }

        if (_doors.IsClosed)
        {
            return new AuthOutcome(AuthStatus.ServerClosing, Guid.Empty);
        }

        AuthOutcome outcome = await _rememberTokens.LoginAsync(token, ct).ConfigureAwait(false);

        // The owner's account has no token, and one kept from before signs nobody into it.
        return outcome.Status == AuthStatus.Ok && _localAccount.Claims(outcome.Username)
            ? new AuthOutcome(AuthStatus.InvalidCredentials, Guid.Empty)
            : this.RefuseKicked(outcome);
    }

    // Outside the throttle's account windows, so that nobody else can lock the owner out. An attempt from another machine
    // still counts against its address.
    private async Task<AuthOutcome> SignInOwnerAsync(string username, string password, string? clientAddress, CancellationToken ct)
    {
        AuthOutcome outcome = await _localAccount.SignInAsync(username, password, clientAddress, ct).ConfigureAwait(false);
        if (outcome.Status != AuthStatus.Ok && !string.IsNullOrWhiteSpace(clientAddress))
        {
            _attempts.Limiter.RecordAddressFailure(clientAddress, _time.GetUtcNow());
        }

        return outcome;
    }

    // Locked is the answer at which the client stops signing in by itself. Asked only once the credentials held, so a
    // stranger learns nothing from it.
    private AuthOutcome RefuseKicked(AuthOutcome outcome) =>
        outcome.Status == AuthStatus.Ok && _kicked.Contains(outcome.AccountId)
            ? new AuthOutcome(AuthStatus.Locked, Guid.Empty)
            : outcome;
}
