// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Identity;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Primitives;

namespace Carbon.Application.Identity;

/// <summary>Changing the password and signing the other devices out (ADR-127).</summary>
public sealed partial class AuthService
{
    private readonly PasswordTryLimiter _passwordTries = new();

    /// <inheritdoc/>
    public async Task<PasswordChangeCode> ChangePasswordAsync(
        Guid accountId,
        string currentPassword,
        string newPassword,
        string? clientAddress,
        CancellationToken ct = default)
    {
        if (_singleplayer.Enabled)
        {
            return PasswordChangeCode.Unavailable;
        }

        if (string.IsNullOrEmpty(currentPassword) || currentPassword.Length > MaxPasswordLength)
        {
            return PasswordChangeCode.WrongPassword;
        }

        bool changing = !string.IsNullOrEmpty(newPassword);
        if (changing && (newPassword.Length < MinPasswordLength || newPassword.Length > MaxPasswordLength))
        {
            return PasswordChangeCode.InvalidNewPassword;
        }

        AccountRecord? account = await _accounts.FindByIdAsync(accountId, ct).ConfigureAwait(false);
        if (account is null)
        {
            return PasswordChangeCode.WrongPassword;
        }

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (_throttle.IsAddressLocked(address, now) || _throttle.IsAccountLocked(accountId, address, now) || !_passwordTries.TryTake(accountId, now))
        {
            return PasswordChangeCode.TooManyTries;
        }

        Bytes32 expectedHash = account.PasswordHash;
        byte[] expectedSalt = account.PasswordSalt;
        bool verified = await this.RunHashAsync(() => _hasher.Verify(currentPassword, expectedHash, expectedSalt), ct).ConfigureAwait(false);
        if (!verified)
        {
            _throttle.RecordAccountFailure(accountId, address, now);
            _throttle.RecordAddressFailure(address, now);
            return PasswordChangeCode.WrongPassword;
        }

        _throttle.ClearAccount(accountId, address);
        if (!changing)
        {
            // The other clients keep the password that still works and would sign in again within a second.
            this.Kicked.Mark(accountId);
        }
        else if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            return PasswordChangeCode.SamePassword;
        }
        else
        {
            (Bytes32 hash, byte[] salt) = await this.RunHashAsync(
                () =>
                {
                    _hasher.HashPassword(newPassword, out Bytes32 h, out byte[] s);
                    return (h, s);
                },
                ct).ConfigureAwait(false);
            if (!await _accounts.TryChangePasswordAsync(accountId, expectedSalt, hash, salt, ct).ConfigureAwait(false))
            {
                return PasswordChangeCode.WrongPassword;
            }
        }

        // Past this point the change stands, so a cancelled request must not leave a remembered sign-in behind.
        await this.RevokeRememberTokensAsync(accountId, CancellationToken.None).ConfigureAwait(false);
        if (_logger is not null && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "[Account] {Event} AccountId={AccountId}",
                changing ? "password_changed" : "other_devices_signed_out",
                accountId);
        }

        return PasswordChangeCode.Ok;
    }

    /// <inheritdoc/>
    public Task RevokeRememberTokensAsync(Guid accountId, CancellationToken ct = default) =>
        _rememberTokens.RevokeAccountAsync(accountId, ct);
}
