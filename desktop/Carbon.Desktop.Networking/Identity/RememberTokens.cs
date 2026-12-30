// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Passwords;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.Passwords.S2C;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Contracts.Identity.Tokens.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Connection.Auth;
using Carbon.Desktop.Networking.Core;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>
/// The remember-me tokens: issued and revoked, and the change of password, which ends the old ones and needs a new one.
/// </summary>
/// <param name="connection">The session's connection, which also keeps the sign-in for a reconnect.</param>
/// <param name="onNewConnection">Drops the old world before a new connection is used.</param>
internal sealed class RememberTokens(ServerConnection connection, Action onNewConnection)
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Action _onNewConnection = onNewConnection ?? throw new ArgumentNullException(nameof(onNewConnection));

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<RememberTokenGrant?> RequestRememberTokenAsync(CancellationToken ct = default)
    {
        TcpSession tcp = _connection.RequireSignedInTcp();
        RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<IssueRememberToken> lease = PacketFactory<IssueRememberToken>.Acquire();
        using IssueRememberTokenReply reply = await tcp.RequestAsync<IssueRememberTokenReply>(
            lease.Value,
            reqOpts,
            predicate: null,
            ct).ConfigureAwait(false);

        RememberTokenGrant? grant = reply.Status == OpStatus.Ok && !reply.Token.IsZero
            ? new RememberTokenGrant(reply.Token, DateTimeOffset.FromUnixTimeMilliseconds(reply.ExpiresAtUnixMs))
            : null;
        reply.Token = Bytes32.Zero; // the pooled reply must not keep the secret
        return grant;
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<PasswordChangeOutcome> ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        string? rememberedUsername,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        ArgumentNullException.ThrowIfNull(newPassword);
        PasswordChangeCode code;
        try
        {
            TcpSession tcp = _connection.RequireSignedInTcp();
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(10000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<ChangePassword> lease = PacketFactory<ChangePassword>.Acquire();
            lease.Value.CurrentPassword = currentPassword;
            lease.Value.NewPassword = newPassword;
            try
            {
                using ChangePasswordReply reply = await tcp.RequestAsync<ChangePasswordReply>(
                    lease.Value,
                    reqOpts,
                    predicate: null,
                    ct).ConfigureAwait(false);
                code = reply.Code;
            }
            finally
            {
                // The pooled request must not keep the secrets.
                lease.Value.CurrentPassword = string.Empty;
                lease.Value.NewPassword = string.Empty;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await Console.Error.WriteLineAsync($"[Auth] Password change got no answer: {ex.Message}").ConfigureAwait(false);
            return new PasswordChangeOutcome(null);
        }

        if (code != PasswordChangeCode.Ok)
        {
            return new PasswordChangeOutcome(code);
        }

        TokenRenewal renewal = _connection.SignIn.PasswordChanged(newPassword, rememberedUsername);
        if (renewal == TokenRenewal.None)
        {
            return new PasswordChangeOutcome(code);
        }

        RememberTokenGrant? grant = null;
        try
        {
            grant = await this.RequestRememberTokenAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && !ct.IsCancellationRequested)
        {
            // The password is changed all the same; the next start asks for it.
            await Console.Error.WriteLineAsync($"[Auth] No new remembered sign-in: {ex.Message}").ConfigureAwait(false);
        }

        if (renewal == TokenRenewal.ForReconnect && grant is { } issued)
        {
            _connection.SignIn.ReplaceToken(issued.Token);
        }

        return new PasswordChangeOutcome(code, grant);
    }

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task RevokeRememberTokenAsync(string host, ushort tcpPort, Bytes32 token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0 || token.IsZero)
        {
            return;
        }

        try
        {
            TcpSession tcp = await _connection.OpenAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(3000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
            using PacketScope<RevokeRememberToken> lease = PacketFactory<RevokeRememberToken>.Acquire();
            lease.Value.Token = token;
            try
            {
                using MutationResult _ = await tcp.RequestAsync<MutationResult>(lease.Value, reqOpts, MutationReplies.RevokeRememberToken, ct).ConfigureAwait(false);
            }
            finally
            {
                lease.Value.Token = Bytes32.Zero; // the pooled request must not keep the secret
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Best effort: the local copy is deleted regardless, and the token expires on the server by itself.
            await Console.Error.WriteLineAsync($"[Auth] Could not revoke the remembered sign-in: {ex.Message}").ConfigureAwait(false);
        }
    }
}
