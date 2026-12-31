// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Connection;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>The TCP link of the connection as the thing a ping is sent on; none while it is broken or being rebuilt.</summary>
internal sealed class LinkPingTarget(ServerConnection connection) : IPingTarget
{
    /// <inheritdoc/>
    public object? Link =>
        connection.LinkState == SessionLinkState.Online && connection.Tcp is { IsConnected: true } tcp ? tcp : null;

    /// <inheritdoc/>
    public async Task<double> PingAsync(object link, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        return await ((TcpSession)link).PingAsync((int)PingMeter.Timeout.TotalMilliseconds, ct).ConfigureAwait(false);
    }
}
