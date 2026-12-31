// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Commands;
using Carbon.Host.Composition.Commands;
using Carbon.Host.Composition.Network;
using Carbon.Host.Composition.Runtime;
using Carbon.Host.Configuration.Reload;
using Carbon.Host.Launch;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Lifecycle.Singleplayer;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition.Steps;

/// <summary>Builds the command engine, binds the mods' commands to it and starts the config watcher.</summary>
internal static class CommandStep
{
    /// <summary>Creates the commands. The caller closes what comes back.</summary>
    public static HostCommands Create(
        HostSettings settings,
        HostWorlds worlds,
        HostCommunity community,
        HostAccounts accounts,
        HostMonitoring monitoring,
        StopRequest stop,
        ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        community.Evidence.AccountOfConnection = connectionId =>
            worlds.Roles.TryGetCaller(connectionId, string.Empty, out Carbon.Abstractions.Permissions.CommandCaller? caller) ? caller!.AccountId : System.Guid.Empty;

        LocalNetworkControl? network = launch.Singleplayer is null ? null : LocalNetworkComposition.Create(worlds, launch, logger);
        WorldPause? pause = launch.Singleplayer is null ? null : new WorldPause(() => worlds.Directory.CountHeldByPause(worlds.OwnerEnd.HasEnded), () => worlds.Door.IsOpen, logger);

        // ADR-203 D10: the calls stop with the word to stop, before anything of the world is taken down.
        _ = stop.Source.Token.Register(() => network?.End());

        (CommandDispatcher dispatcher, ParentProcessWatchdog watchdog) = HostCommandComposition.Create(
            new CommandSession(launch.Singleplayer, launch.ParentPid, stop.Source, pause, network),
            new CommandWorld(worlds.Directory, community.Chat, worlds.Wire.Sinks.Commands, community.Modding, worlds.Config, community.Evidence),
            new CommandAccounts(worlds.Authorization, worlds.Roles, accounts.Stores.Accounts, accounts.Stores.RememberTokens, worlds.Wire.Transports, accounts.Kicked),
            new CommandOperations(monitoring.Countdown, monitoring.Status, monitoring.Backups), logger);

        HostModdingComposition.BindHotReload(worlds.Config, community.Modding, worlds.Directory.Operator, community.Chat.Roster, dispatcher, FixedTickClock.WorldTickRate, logger);

        // Hot reload swaps the served manifest and the running domains together; watched once every step is registered.
        return new HostCommands
        {
            Pause = pause,
            Watchdog = watchdog,
            Dispatcher = dispatcher,
            Authorization = worlds.Authorization,
            Watcher = launch.Content.HotReload ? new ConfigHotReloadWatcher(worlds.Config, logger) : null,
        };
    }
}
