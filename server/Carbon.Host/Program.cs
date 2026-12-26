// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Host.Composition;
using Carbon.Host.Lifecycle;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;

namespace Carbon.Host;

/// <summary>
/// Entry point for the Native-AOT Carbon dedicated game server host.
/// </summary>
public static class Program
{
    /// <summary>
    /// Config documents the server uses but never sends to clients: drop rates, Lucky Wheel roll weights, price tunables,
    /// and spawn rules are server decisions a client has no reason to see.
    /// </summary>
    internal static readonly string[] ServerOnlyDocuments = ["chat", "economy", "farming_odds", "fishing", "loot", "lucky_wheel_odds", "pets", "props", "rift", "roles", "seasons", "spawning", "tower", "traders", "treasure", "weather", "world_boss"];

    /// <summary>Documents that are the operator's own: a mod cannot overlay them.</summary>
    internal static readonly string[] OperatorDocuments = ["roles"];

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

    // The steps of the start in their order. What a step opens is closed here, last opened first.
    private static async Task<HostExitCode> StartAsync(
        HostSettings settings, ILoggerFactory loggers, ILogger logger, Func<IWorldSimulationLoop, IWorldSimulationLoop> tickLoop)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded server configuration from {Path}.", ConfigurationManager.Instance.ConfigFilePath);
        }

        using StopRequest stop = new(logger, settings.Operations.StopNoticeSeconds);
        using HostStores stores = await StoreStep.OpenAsync(settings.Launch).ConfigureAwait(false);
        HostContent content = ContentStep.Load(settings.Launch, logger);
        HostWorlds worlds = WorldStep.Create(settings, content, stores, WireStep.Create(loggers), logger);
        using HostCommunity community = await CommunityStep.CreateAsync(content, stores, worlds, logger).ConfigureAwait(false);
        using HostAccounts accounts = AccountStep.Create(settings, stores, worlds, logger);
        await WorldBootStep.LoadAsync(settings, worlds, community, logger).ConfigureAwait(false);

        if (settings.Launch.VerifyBoot)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Boot verification succeeded (Provider={Provider}, Seed={Seed}, GeneratorVersion={Version}).",
                    settings.Launch.Database.Provider,
                    settings.Launch.World.Seed,
                    AuthoritativeWorld.GeneratorVersion);
            }

            return HostExitCode.Stopped;
        }

        await OwnerStep.ProvisionAsync(settings, stores, accounts, logger).ConfigureAwait(false);
        stop.WatchConsole();
        HostMonitoring monitoring = MonitoringStep.Create(settings, stores, worlds, community, stop, logger);
        using HostCommands commands = CommandStep.Create(settings, worlds, community, accounts, monitoring, stop, logger);
        HostNetwork network = NetworkStep.Build(settings, worlds, community, accounts, commands, stop, logger);
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable scope = network.ConfigureAwait(false);
        WorldTickRunner ticks = TickStep.Create(tickLoop, worlds, community, monitoring, stop, loggers);
        return await RunStep.RunAsync(network, ticks, commands, monitoring, stop, logger).ConfigureAwait(false);
    }
}
