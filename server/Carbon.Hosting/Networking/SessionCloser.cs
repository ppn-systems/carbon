// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Runtime.Extensions;

namespace Carbon.Hosting.Networking;

/// <summary>
/// Tells a connection why it ends, then closes it: its hero is played from a newer one (ADR-138), or the owner of a local
/// world shut it or sent the player out (ADR-203 D7).
/// </summary>
internal sealed class SessionCloser(SessionTransportRegistry transports, ILogger logger)
{
    // A connection that takes no bytes is closed without the notice.
    private static readonly TimeSpan s_sendLimit = TimeSpan.FromSeconds(5);

    /// <summary>Starts telling and closing a connection whose hero is played elsewhere. Nothing waits for it.</summary>
    public void Dismiss(ulong connectionId) => _ = this.SendAwayAsync(connectionId, SystemNoticeKind.EnteredElsewhere);

    /// <summary>Tells the stream connection <paramref name="reason"/> and closes it.</summary>
    public async Task SendAwayAsync(ulong connectionId, SystemNoticeKind reason)
    {
        try
        {
            if (transports.ResolveHub()?.GetConnection(connectionId) is { IsDisposed: false } connection)
            {
                using CancellationTokenSource limit = new(s_sendLimit);
                using PacketScope<SystemNoticeEvent> lease = PacketFactory<SystemNoticeEvent>.Acquire();
                SystemNoticeEvent notice = lease.Value;
                notice.Kind = reason;
                notice.Args = [];
                notice.NoticeId = 0U;
                await connection.SendAsync(notice, enableEncrypt: connection.Algorithm != CipherSuiteType.None, limit.Token)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug(ex, "Telling connection {ConnectionId} why it ends ({Reason}) failed.", connectionId, reason);
            }
        }
        finally
        {
            transports.DisconnectSession(connectionId, reason.ToString());
        }
    }
}
