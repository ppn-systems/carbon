// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Configuration;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;
using Nalix.Runtime.Handlers;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// The lines that say the server listens: one for the operator's log and, for a local world, one on standard output that
/// the client waits for.
/// </summary>
internal sealed class HostReadyNotice(ServerLaunch launch, ushort tcpPort, ushort webSocketPort, string webSocketPath, ILogger logger)
{
    /// <summary>Writes both.</summary>
    public async Task WriteAsync()
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            DatabaseProvider provider = launch.Database.Provider;
            logger.LogInformation(
                "Carbon.Host ready (Provider={Provider}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                provider,
                launch.World.Seed,
                FixedTickClock.WorldTickRate,
                tcpPort,
                launch.Listeners.UdpPort,
                webSocketPort,
                webSocketPath,
                Convert.ToHexString(HandshakeHandlers.ServerPublicKey.AsSpan()));
        }

        if (launch.Singleplayer is not null)
        {
            await Console.Out.WriteLineAsync($"CARBON_HOST_READY tcp={tcpPort} udp={launch.Listeners.UdpPort}").ConfigureAwait(false);
            await Console.Out.FlushAsync().ConfigureAwait(false);
        }
    }
}
