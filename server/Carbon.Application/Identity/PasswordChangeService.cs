// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Contracts.Identity;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Primitives;

namespace Carbon.Application.Identity;

/// <summary>
/// The whole of ADR-127 D3 to D5: check the current password under the sign-in throttle, store the new one, revoke the
/// remembered sign-ins and close the account's other sessions.
/// </summary>
public sealed class PasswordChangeService : IPasswordChangeService
{
    private readonly IAccountStore _accounts;
    private readonly IPasswordHasher _hasher;
    private readonly IRememberTokenStore _rememberTokens;
    private readonly LoginRateLimiter _throttle;
    private readonly PasswordHashGate _hashGate;
    private readonly KickedAccounts _heldOut;
    private readonly IConnectionRoleTracker _roles;
    private readonly IConnectionDisconnectPort _disconnect;
    private readonly TimeProvider _time;
    private readonly ILogger? _logger;
    private readonly bool _singleplayer;
    private readonly PasswordTryLimiter _tries = new();

    /// <summary>Initializes a new instance of the <see cref="PasswordChangeService"/> class.</summary>
    /// <param name="accounts">The account store.</param>
    /// <param name="hasher">The password hasher.</param>
    /// <param name="rememberTokens">The remembered sign-ins.</param>
    /// <param name="throttle">The throttle sign-in uses.</param>
    /// <param name="hashGate">The gate sign-in hashes behind.</param>
    /// <param name="heldOut">The accounts sign-in refuses for a moment.</param>
    /// <param name="roles">Which connections are signed in to an account.</param>
    /// <param name="disconnect">Closes a session.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Log of the security event.</param>
    /// <param name="singleplayer">A singleplayer host has no passwords (ADR-064).</param>
    public PasswordChangeService(
        IAccountStore accounts,
        IPasswordHasher hasher,
        IRememberTokenStore rememberTokens,
        LoginRateLimiter throttle,
        PasswordHashGate hashGate,
        KickedAccounts heldOut,
        IConnectionRoleTracker roles,
        IConnectionDisconnectPort disconnect,
        TimeProvider? time = null,
        ILogger? logger = null,
        SingleplayerAuthOptions? singleplayer = null)
    {
        _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _rememberTokens = rememberTokens ?? throw new ArgumentNullException(nameof(rememberTokens));
        _throttle = throttle ?? throw new ArgumentNullException(nameof(throttle));
        _hashGate = hashGate ?? throw new ArgumentNullException(nameof(hashGate));
        _heldOut = heldOut ?? throw new ArgumentNullException(nameof(heldOut));
        _roles = roles ?? throw new ArgumentNullException(nameof(roles));
        _disconnect = disconnect ?? throw new ArgumentNullException(nameof(disconnect));
        _time = time ?? TimeProvider.System;
        _logger = logger;
        _singleplayer = singleplayer?.Enabled == true;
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
        if (_singleplayer)
        {
            return PasswordChangeCode.Unavailable;
        }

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

        DateTimeOffset now = _time.GetUtcNow();
        string? address = string.IsNullOrWhiteSpace(clientAddress) ? null : clientAddress;
        if (_throttle.IsAddressLocked(address, now) || _throttle.IsAccountLocked(accountId, address, now) || !_tries.TryTake(accountId, now))
        {
            return PasswordChangeCode.TooManyTries;
        }

        Bytes32 expectedHash = account.PasswordHash;
        byte[] expectedSalt = account.PasswordSalt;
        bool verified = await _hashGate.RunAsync(() => _hasher.Verify(currentPassword, expectedHash, expectedSalt), ct).ConfigureAwait(false);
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
            _heldOut.Mark(accountId);
        }
        else if (!PasswordRules.IsDifferent(currentPassword, newPassword))
        {
            return PasswordChangeCode.SamePassword;
        }
        else
        {
            (Bytes32 hash, byte[] salt) = await _hashGate.RunAsync(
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

        // Past this point the change stands, so nothing below is cancelled with the request.
        _ = await _rememberTokens.RevokeAccountAsync(accountId, CancellationToken.None).ConfigureAwait(false);
        this.CloseOtherSessions(accountId, keptConnectionId);

        // A session being closed may have asked for a remember-me token meanwhile.
        _ = await _rememberTokens.RevokeAccountAsync(accountId, CancellationToken.None).ConfigureAwait(false);
        if (_logger is not null && _logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "[Account] {Event} AccountId={AccountId}",
                changing ? "password_changed" : "other_devices_signed_out",
                accountId);
        }

        return PasswordChangeCode.Ok;
    }

    private void CloseOtherSessions(Guid accountId, ulong keptConnectionId)
    {
        List<ulong> connections = [];
        _roles.CollectConnectionsForAccount(accountId, connections);
        for (int i = 0; i < connections.Count; i++)
        {
            if (connections[i] != keptConnectionId)
            {
                _disconnect.DisconnectSession(connections[i], "signed_out_elsewhere");
            }
        }
    }
}
