// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>
/// One attempt to sign in, whichever the way: check the address and what was given, open the link, ask, keep the sign-in
/// for a reconnect and tell the failures apart.
/// </summary>
/// <param name="connection">The session's connection, which also keeps the sign-in for a reconnect.</param>
/// <param name="onNewConnection">Drops the old world before a new connection is used.</param>
internal sealed class SignInAttempt(ServerConnection connection, Action onNewConnection)
{
    // Longer than the server works on a sign-in or a registration (10 s, passwords hashed in a queue): a client that gives
    // up first tears the link down and never hears that the account now exists.
    private const int SignInTimeoutMs = 12_000;

    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Action _onNewConnection = onNewConnection ?? throw new ArgumentNullException(nameof(onNewConnection));

    /// <summary>Signs in at <paramref name="host"/>:<paramref name="tcpPort"/> in the given <paramref name="way"/>.</summary>
    public async Task<AuthenticationOutcome> RunAsync(string host, ushort tcpPort, SignInWay way, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new AuthenticationOutcome(AuthenticationStatus.InvalidEndpoint);
        }

        if (way.Refusal is { } refusal)
        {
            return new AuthenticationOutcome(refusal);
        }

        TcpSession? used = null;
        try
        {
            TcpSession tcp = await _connection.OpenAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            used = tcp;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(SignInTimeoutMs).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using SignInReply result = await way.AskAsync(tcp, reqOpts, ct).ConfigureAwait(false);

            if (result.Status == AuthStatus.Ok)
            {
                _ = _connection.State.SignedIn();
                way.Keep(_connection.SignIn, host.Trim(), tcpPort);
                return new AuthenticationOutcome(way.Accepted, result.AccountId);
            }

            return Answered(result.Status);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            return await RejectedAsync(ex).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await FailedConnection.DropAsync(_connection, used, ex).ConfigureAwait(false);
            return ex is ServerBusyException busy
                ? new AuthenticationOutcome(AuthenticationStatus.ServerBusy, RetryAfter: busy.RetryAfter)
                : new AuthenticationOutcome(AuthenticationStatus.Unreachable);
        }
    }

    private static AuthenticationOutcome Answered(AuthStatus status) => status switch
    {
        AuthStatus.InvalidCredentials => new(AuthenticationStatus.InvalidCredentials),
        AuthStatus.AccountExists => new(AuthenticationStatus.AccountExists),
        AuthStatus.Locked => new(AuthenticationStatus.Locked),
        AuthStatus.InvalidInput => new(AuthenticationStatus.InvalidFormat),
        AuthStatus.ProtocolMismatch => new(AuthenticationStatus.VersionMismatch),
        AuthStatus.ServerClosing => new(AuthenticationStatus.ServerClosing),
        AuthStatus.WorldFull => new(AuthenticationStatus.WorldFull),
        AuthStatus.Ok or _ => new(AuthenticationStatus.Refused, Reason: status.ToString()),
    };

    private static async Task<AuthenticationOutcome> RejectedAsync(RequestRejectedException rejection)
    {
        await Console.Error.WriteLineAsync($"[Auth] Request rejected: {rejection.Reason}").ConfigureAwait(false);
        return RequestRejections.IsTooFast(rejection)
            ? new AuthenticationOutcome(AuthenticationStatus.TooFast)
            : new AuthenticationOutcome(AuthenticationStatus.Refused, Reason: RequestRejections.ReasonText(rejection));
    }
}
