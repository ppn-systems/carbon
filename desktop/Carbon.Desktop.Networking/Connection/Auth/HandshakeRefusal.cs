// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.ProtocolFrames;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection.Auth;

/// <summary>
/// Connects a session and ends the attempt at once when the server refuses it. The SDK's handshake waits only for its
/// challenge, so a refusal directive would otherwise leave the player waiting until the handshake times out. The connect
/// runs on the caller's thread and the pool; the refusal arrives on the network thread.
/// </summary>
internal static class HandshakeRefusal
{
    /// <summary>Connects and handshakes, or throws <see cref="ServerBusyException"/> as soon as the server says it will not.</summary>
    public static async Task ConnectAsync(TcpSession tcp, string host, ushort port, CancellationToken ct)
    {
        using CancellationTokenSource refused = CancellationTokenSource.CreateLinkedTokenSource(ct);
        TimeSpan? retryAfter = null;
        using IDisposable subscription = tcp.On<Directive>(directive =>
        {
            if (RetryAfter(directive) is TimeSpan wait)
            {
                retryAfter = wait;
                refused.Cancel();
            }
        });

        try
        {
            await tcp.ConnectAsync(host, port, refused.Token).ConfigureAwait(false);
            await tcp.HandshakeAsync(refused.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && retryAfter is not null && !ct.IsCancellationRequested)
        {
            throw new ServerBusyException(retryAfter.Value);
        }
    }

    /// <summary>
    /// The wait a directive that refuses traffic names, in <c>Arg1</c> as milliseconds (zero when it names none), or
    /// <see langword="null"/> for any other directive.
    /// </summary>
    public static TimeSpan? RetryAfter(Directive directive) =>
        directive.Type == ControlType.FAIL && RequestRejections.IsForRate(directive.Reason)
            ? TimeSpan.FromMilliseconds(directive.Arg1)
            : null;
}
