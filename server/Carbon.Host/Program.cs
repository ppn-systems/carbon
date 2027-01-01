// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Host.Lifecycle;
using Carbon.Hosting;
using Carbon.Hosting.Composition;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Lifecycle;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;

namespace Carbon.Host;

/// <summary>
/// Entry point for the Native-AOT Carbon dedicated game server host: the program around a <see cref="CarbonServer"/>.
/// </summary>
public static class Program
{
    /// <summary>Checks the database schema, initializes the authoritative world, and runs listeners until shutdown.</summary>
    public static Task<int> Main(string[] args) => RunAsync(args, static world => world);

    /// <summary>
    /// <see cref="Main"/> with <paramref name="tickLoop"/> wrapping the world the tick runner drives, so that
    /// <c>tools/load-bots</c> can time the ticks of this host.
    /// </summary>
    internal static async Task<int> RunAsync(string[] args, Func<IWorldSimulationLoop, IWorldSimulationLoop> tickLoop)
    {
        ArgumentNullException.ThrowIfNull(args);
        return (int)await HostBoundary.RunAsync(args, (settings, loggers, logger) => StartAsync(settings, loggers, logger, tickLoop))
            .ConfigureAwait(false);
    }

    // The process around the server: its signals, its standard streams and the watch on its parent.
    private static async Task<HostExitCode> StartAsync(
        HostSettings settings, ILoggerFactory loggers, ILogger logger, Func<IWorldSimulationLoop, IWorldSimulationLoop> tickLoop)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded server configuration from {Path}.", ConfigurationManager.Instance.ConfigFilePath);
        }

        // Registered before the stores are opened and disposed after they are closed: a second SIGTERM while they close
        // must not end the process.
        using CancellationTokenSource stop = new();
        CarbonServer? server = null;
        using IDisposable termination = TerminationSignal.Register(
            stop, logger, () => server?.TryBeginStop(settings.Operations.StopNoticeSeconds) == true);
        (ServerLaunch launch, ServerFolders folders) = HostFolders.Resolve(settings.Launch);
        ParentProcessWatchdog? watchdog = null;
        try
        {
            ServerSetup setup = new()
            {
                Launch = launch,
                Folders = folders,
                Loggers = loggers,
                Operations = settings.Operations,
                TickLoop = tickLoop,
                OnReady = ports => SayReadyAsync(launch, ports),
                OnDoorChanged = static (open, guests) => Console.Out.WriteLine(SidecarLanStatus.Format(open, guests)),
                // Ctrl+C is the same orderly stop.
                OnBooted = _ => Console.CancelKeyPress += (_, e) =>
                {
                    e.Cancel = true;
                    stop.Cancel();
                },
                OnServing = serving => watchdog = Attend(serving, launch, stop, logger),
            };
            server = CarbonServer.Start(setup, stop.Token);
            return await server.Completion.ConfigureAwait(false);
        }
        finally
        {
            watchdog?.Dispose();
        }
    }

    // A local world listens to its parent, a public server to its console.
    private static ParentProcessWatchdog Attend(CarbonServer server, ServerLaunch launch, CancellationTokenSource stop, ILogger logger)
    {
        bool local = launch.Singleplayer is not null;
        if (!local)
        {
            _ = new ServerConsoleCommandLoop(server.Dispatcher, server.Roles, logger).StartBackground(server.Stopping);
        }

        return new ParentProcessWatchdog(
            launch.ParentPid,
            watchStdinEof: local,
            stop,
            onControlLine: local ? new SingleplayerControlChannel(server).HandleLine : null,
            logger: logger,
            // Guests are told why before the host stops (ADR-203 D7).
            beforeStop: local ? () => server.SetLanOpen(false) : null);
    }

    // The line a local world's client waits for.
    private static async Task SayReadyAsync(ServerLaunch launch, ServerPorts ports)
    {
        if (launch.Singleplayer is not null)
        {
            await Console.Out.WriteLineAsync($"CARBON_HOST_READY tcp={ports.Tcp} udp={ports.Udp}").ConfigureAwait(false);
            await Console.Out.FlushAsync().ConfigureAwait(false);
        }
    }
}
