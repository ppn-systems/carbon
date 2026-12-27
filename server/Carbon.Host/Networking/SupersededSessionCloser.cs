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

namespace Carbon.Host.Networking;

/// <summary>
/// Tells a connection that its hero is played from a newer one, then closes it (ADR-138). Nothing waits for it.
/// </summary>
internal sealed class SupersededSessionCloser(SessionTransportRegistry transports, ILogger logger)
{
    // A connection that takes no bytes is closed without the notice.
    private static readonly TimeSpan s_sendLimit = TimeSpan.FromSeconds(5);

    /// <summary>Starts telling and closing the stream connection.</summary>
    public void Dismiss(ulong connectionId) => _ = this.TellAndCloseAsync(connectionId);

    private async Task TellAndCloseAsync(ulong connectionId)
    {
        try
        {
            if (transports.ResolveHub()?.GetConnection(connectionId) is { IsDisposed: false } connection)
            {
                using CancellationTokenSource limit = new(s_sendLimit);
                using PacketScope<SystemNoticeEvent> lease = PacketFactory<SystemNoticeEvent>.Acquire();
                SystemNoticeEvent notice = lease.Value;
                notice.Kind = SystemNoticeKind.EnteredElsewhere;
                notice.Args = [];
                notice.NoticeId = 0U;
                notice.ServerTick = 0UL;
                await connection.SendAsync(notice, enableEncrypt: connection.Algorithm != CipherSuiteType.None, limit.Token)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug(ex, "Telling connection {ConnectionId} that its hero is played elsewhere failed.", connectionId);
            }
        }
        finally
        {
            transports.DisconnectSession(connectionId, "entered_elsewhere");
        }
    }
}
