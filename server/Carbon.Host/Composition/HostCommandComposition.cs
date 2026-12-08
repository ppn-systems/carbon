// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Configuration.Modding;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

/// <summary>
/// Composes the built-in slash command engine, operational reload/shutdown port, and singleplayer
/// sidecar control watchdog for <c>Carbon.Host</c> (ADR-065).
/// </summary>
internal static class HostCommandComposition
{
    /// <summary>Creates the server <see cref="CommandDispatcher"/> and singleplayer/parent watchdog.</summary>
    internal static (CommandDispatcher Dispatcher, ParentProcessWatchdog Watchdog) Create(
        HostRuntimeOptions options,
        WorldDirectory world,
        ChatService chat,
        WorldOutboundSink outboundSink,
        RoleCommandAuthorization authorization,
        ConnectionRoleTracker roleTracker,
        IAccountStore accounts,
        IRememberTokenStore rememberTokens,
        SessionTransportRegistry transportRegistry,
        GameConfigStore config,
        string rolesConfigPath,
        CancellationTokenSource shutdownCts,
        ILogger logger,
        ModScriptRuntime? modScripts = null,
        IModScriptContext? modScriptContext = null)
    {
        ServerLifecyclePort lifecycle = new(authorization, config, rolesConfigPath, shutdownCts);
        CommandDispatcher commandDispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            ZoneTransfer = world,
            Roster = chat,
            ChatModeration = chat,
            OutboundSink = outboundSink,
            Authorization = authorization,
            RoleTracker = roleTracker,
            Accounts = accounts,
            RememberTokens = rememberTokens,
            Logger = logger,
            DisconnectPort = transportRegistry,
            ServerLifecycle = lifecycle,
            LoadedMods = () => config.LoadedMods,
            ModScripts = modScripts,
            ModScriptContext = modScriptContext,
        });

        SingleplayerControlChannel? controlChannel = options.Singleplayer
            ? new SingleplayerControlChannel(roleTracker, commandDispatcher, logger)
            : null;
        ParentProcessWatchdog parentWatchdog = new(
            options.ParentPid,
            watchStdinEof: options.Singleplayer,
            shutdownCts,
            onControlLine: controlChannel is not null ? controlChannel.HandleLine : null,
            logger: logger);

        return (commandDispatcher, parentWatchdog);
    }

    private sealed class ServerLifecyclePort(
        RoleCommandAuthorization authorization,
        GameConfigStore config,
        string rolesConfigPath,
        CancellationTokenSource shutdownCts) : IServerLifecyclePort
    {
        public (bool Ok, uint ManifestVersion) ReloadConfig()
        {
            RoleCatalog reloadedRoles = FileRoleCatalogLoader.LoadFromFileOrDefault(rolesConfigPath);
            authorization.UpdateCatalog(reloadedRoles);
            _ = config.Reload();
            return (true, config.ManifestVersion);
        }

        public void RequestShutdown() => shutdownCts.Cancel();
    }
}
