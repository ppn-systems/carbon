// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Runtime.Launch;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;
using Nalix.Runtime.Handlers;

namespace Carbon.Runtime.Lifecycle;

/// <summary>
/// What says the server listens: a line for the operator's log, then whoever waits for it.
/// </summary>
internal sealed class HostReadyNotice(ServerLaunch launch, ushort tcpPort, ushort webSocketPort, string webSocketPath, ILogger logger, Func<ServerPorts, Task>? onReady)
{
    /// <summary>Writes the line and tells.</summary>
    public async Task WriteAsync()
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Carbon.Host ready (Database={Database}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                launch.Database.Directory,
                launch.WorldSeed,
                FixedTickClock.WorldTickRate,
                tcpPort,
                launch.Listeners.UdpPort,
                webSocketPort,
                webSocketPath,
                Convert.ToHexString(HandshakeHandlers.ServerPublicKey.AsSpan()));
        }

        if (onReady is not null)
        {
            await onReady(new ServerPorts(tcpPort, launch.Listeners.UdpPort, webSocketPort)).ConfigureAwait(false);
        }
    }
}
