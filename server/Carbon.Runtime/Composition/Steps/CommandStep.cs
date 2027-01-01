// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Commands;
using Carbon.Runtime.Composition.Commands;
using Carbon.Runtime.Composition.Network;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Composition.Runtime;
using Carbon.Runtime.Configuration.Reload;
using Carbon.Runtime.Launch;
using Carbon.Runtime.Lifecycle.Singleplayer;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>Builds the command engine, binds the mods' commands to it and starts the config watcher.</summary>
internal static class CommandStep
{
    /// <summary>Creates the commands. The caller closes what comes back.</summary>
    public static ServerCommands Create(
        ServerSettings settings,
        ServerWorlds worlds,
        ServerCommunity community,
        ServerAccounts accounts,
        ServerMonitoring monitoring,
        Action<bool, IReadOnlyList<string>>? onDoorChanged,
        ILogger logger)
    {
        ServerLaunch launch = settings.Launch;
        community.Evidence.AccountOfConnection = connectionId =>
            worlds.Roles.TryGetCaller(connectionId, string.Empty, out Carbon.Abstractions.Permissions.CommandCaller? caller) ? caller!.AccountId : System.Guid.Empty;

        LocalNetworkControl? network = launch.Singleplayer is null ? null : LocalNetworkComposition.Create(worlds, launch, onDoorChanged, logger);
        WorldPause? pause = launch.Singleplayer is null ? null : new WorldPause(() => worlds.Directory.CountHeldByPause(worlds.OwnerEnd.HasEnded), () => worlds.Door.IsOpen, logger);

        // ADR-203 D10: the calls stop with the word to stop, before anything of the world is taken down.
        _ = monitoring.Stop.Token.Register(() => network?.End());

        (CommandDispatcher dispatcher, LocalWorldControls? controls) = HostCommandComposition.Create(
            new CommandSession(launch.Singleplayer, monitoring.Stop, pause, network),
            new CommandWorld(worlds.Directory, community.Chat, worlds.Wire.Sinks.Commands, community.Modding, worlds.Config, community.Evidence),
            new CommandAccounts(worlds.Roles, accounts.Stores.Accounts, accounts.Stores.RememberTokens, worlds.Wire.Transports, accounts.Kicked),
            new CommandOperations(monitoring.Countdown, monitoring.Status, monitoring.Backups), logger);

        HostModdingComposition.BindHotReload(worlds.Config, community.Modding, worlds.Directory.Operator, community.Chat.Roster, dispatcher, FixedTickClock.WorldTickRate, logger);

        // Hot reload swaps the served manifest and the running domains together; watched once every step is registered.
        return new ServerCommands
        {
            Pause = pause,
            Controls = controls,
            Dispatcher = dispatcher,
            Roles = worlds.Roles,
            Watcher = launch.Content.HotReload ? new ConfigHotReloadWatcher(worlds.Config, logger) : null,
        };
    }
}
