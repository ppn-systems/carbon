// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Host.Composition;
using Carbon.Host.Composition.Steps;
using Carbon.Host.Lifecycle;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;

namespace Carbon.Host;

/// <summary>
/// Entry point for the Native-AOT Carbon dedicated game server host.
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
        await WorldSettingsStep.CheckAsync(stores.Database.WorldSettings, content.Worlds, settings.Launch.WorldSeed).ConfigureAwait(false);
        GameplayEntropy entropy = await EntropyStep.LoadAsync(stores, settings.Launch).ConfigureAwait(false);
        HostWorlds worlds = WorldStep.Create(settings, content, stores, entropy, WireStep.Create(loggers), logger);
        using HostCommunity community = await CommunityStep.CreateAsync(content, stores, worlds, logger).ConfigureAwait(false);
        using HostAccounts accounts = AccountStep.Create(settings, stores, worlds, logger);
        await WorldBootStep.LoadAsync(settings, worlds, community, logger).ConfigureAwait(false);

        if (settings.Launch.VerifyBoot)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Boot verification succeeded (Database={Database}, Seed={Seed}, GeneratorVersion={Version}).",
                    settings.Launch.Database.Directory,
                    settings.Launch.WorldSeed,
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
        WorldTickRunner ticks = TickStep.Create(tickLoop, worlds, community, monitoring, commands.Pause, stop, loggers);
        return await RunStep.RunAsync(network, ticks, commands, monitoring, stop, logger).ConfigureAwait(false);
    }
}
