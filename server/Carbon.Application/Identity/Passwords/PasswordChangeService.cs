// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Identity.Security;
using Carbon.Contracts.Identity.Passwords;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Identity.Passwords;

/// <summary>
/// The whole of ADR-127 D3 to D5: check the current password under the sign-in throttle, store the new one, revoke the
/// remembered sign-ins and close the account's other sessions.
/// </summary>
public sealed class PasswordChangeService : IPasswordChangeService
{
    private readonly AccountStore _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly PasswordChecker _passwords;
    private readonly RememberTokenStore _rememberTokens;
    private readonly LoginAttemptGate _attempts;
    private readonly PasswordHashGate _hashGate;
    private readonly KickedAccounts _heldOut;
    private readonly IConnectionDisconnectPort _disconnect;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly IWorldDoor _door;

    /// <summary>Initializes a new instance of the <see cref="PasswordChangeService"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="hasher">Hashes the new password.</param>
    /// <param name="passwords">Compares the current password, as sign-in does.</param>
    /// <param name="rememberTokens">The remembered sign-ins.</param>
    /// <param name="attempts">The throttle sign-in uses.</param>
    /// <param name="hashGate">The gate sign-in hashes behind.</param>
    /// <param name="heldOut">The accounts sign-in refuses for a moment.</param>
    /// <param name="disconnect">Closes the other sessions.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Log of the security event.</param>
    /// <param name="door">The owner of a local world has no password (ADR-203 D3).</param>
    public PasswordChangeService(
        AccountStore accounts,
        IPasswordHasher hasher,
        PasswordChecker passwords,
        RememberTokenStore rememberTokens,
        LoginAttemptGate attempts,
        PasswordHashGate hashGate,
        KickedAccounts heldOut,
        IConnectionDisconnectPort disconnect,
        TimeProvider time,
        ILogger logger,
        IWorldDoor door)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _passwords = passwords ?? throw new ArgumentNullException(nameof(passwords));
        _rememberTokens = rememberTokens ?? throw new ArgumentNullException(nameof(rememberTokens));
        _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));
        _hashGate = hashGate ?? throw new ArgumentNullException(nameof(hashGate));
        _heldOut = heldOut ?? throw new ArgumentNullException(nameof(heldOut));
        _disconnect = disconnect ?? throw new ArgumentNullException(nameof(disconnect));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _door = door ?? throw new ArgumentNullException(nameof(door));
    }

    /// <inheritdoc/>
    public async Task<PasswordChangeCode> ChangeAsync(
        Guid accountId,
        ulong keptConnectionId,
        string currentPassword,
        string newPassword,
        string? clientAddress,
        CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(currentPassword) || currentPassword.Length > PasswordRules.MaxLength)
        {
            return PasswordChangeCode.WrongPassword;
        }

        bool changing = !string.IsNullOrEmpty(newPassword);
        if (changing && !PasswordRules.IsAllowedLength(newPassword))
        {
            return PasswordChangeCode.InvalidNewPassword;
        }

        AccountRecord? account = await _accounts.FindByIdAsync(accountId, ct).ConfigureAwait(false);
        if (account is null)
        {
            return PasswordChangeCode.WrongPassword;
        }

        if (_door.IsOwnerName(account.Username))
        {
            return PasswordChangeCode.Unavailable;
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        LoginRateLimiter throttle = _attempts.Limiter;

        // Admitted as a sign-in's check is, so requests sent at once get no more tries than requests sent one by one.
        using IDisposable? attempt = await _attempts.AdmitAsync(accountId, address, ct).ConfigureAwait(false);
        if (attempt is null || !throttle.TrySpendPasswordTry(accountId, now))
        {
            return PasswordChangeCode.TooManyTries;
        }

        PasswordVerifier expected = account.PasswordVerifier;
        PasswordCheck check = await _passwords.CheckAsync(currentPassword, expected, ct).ConfigureAwait(false);
        if (check == PasswordCheck.Wrong)
        {
            throttle.RecordAccountFailure(accountId, address, now);
            throttle.RecordAddressFailure(address, now);
            return PasswordChangeCode.WrongPassword;
        }

        throttle.ClearAccount(accountId, address);
        if (!changing)
        {
            // The other clients keep the password that still works and would sign in again within a second.
            _heldOut.Mark(accountId);
        }
        else if (!PasswordRules.IsDifferent(currentPassword, newPassword))
        {
            return PasswordChangeCode.SamePassword;
        }
        else
        {
            PasswordVerifier verifier = await _hashGate.RunAsync(() => _hasher.Hash(newPassword), ct).ConfigureAwait(false);
            if (!await _accounts.TryChangePasswordAsync(accountId, expected, verifier, ct).ConfigureAwait(false) &&
                !await this.TryChangeRenewedAsync(accountId, currentPassword, expected, verifier, ct).ConfigureAwait(false))
            {
                return PasswordChangeCode.WrongPassword;
            }
        }

        // Past this point the change stands, so nothing below is cancelled with the request.
        _ = await _rememberTokens.RevokeAccountAsync(accountId, CancellationToken.None).ConfigureAwait(false);
        _disconnect.DisconnectAccount(accountId, keptConnectionId, "signed_out_elsewhere");

        // A session being closed may have asked for a remember-me token meanwhile.
        _ = await _rememberTokens.RevokeAccountAsync(accountId, CancellationToken.None).ConfigureAwait(false);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "[Account] {Event} AccountId={AccountId}",
                changing ? "password_changed" : "other_devices_signed_out",
                accountId);
        }

        return PasswordChangeCode.Ok;
    }

    // A renewal of the same password (ADR-131) may have landed since it was checked: then write once more, over that value.
    private async Task<bool> TryChangeRenewedAsync(
        Guid accountId,
        string currentPassword,
        PasswordVerifier expected,
        PasswordVerifier verifier,
        CancellationToken ct)
    {
        AccountRecord? stored = await _accounts.FindStoredByIdAsync(accountId, ct).ConfigureAwait(false);
        if (stored is null || stored.PasswordVerifier.Equals(expected))
        {
            return false;
        }

        PasswordVerifier renewed = stored.PasswordVerifier;
        PasswordCheck check = await _passwords.CheckAsync(currentPassword, renewed, ct).ConfigureAwait(false);
        return check != PasswordCheck.Wrong &&
            await _accounts.TryChangePasswordAsync(accountId, renewed, verifier, ct).ConfigureAwait(false);
    }
}
