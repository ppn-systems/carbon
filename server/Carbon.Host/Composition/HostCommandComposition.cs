// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Identity;
using Carbon.Application.Permissions;
using Carbon.Application.World;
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
        ChatParts chat,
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
        HostModdingRuntime? modding = null,
        KickedAccounts? kicked = null,
        StopCountdown? countdown = null,
        IServerStatusPort? status = null,
        IServerBackupPort? backup = null,
        IChatEvidence? evidence = null)
    {
        ServerLifecyclePort lifecycle = new(authorization, config, rolesConfigPath, shutdownCts, logger);
        CommandDispatcher commandDispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            ZoneTransfer = world,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            ChatEvidence = evidence,
            Notices = chat.Notices,
            OutboundSink = outboundSink,
            Authorization = authorization,
            RoleTracker = roleTracker,
            Accounts = accounts,
            RememberTokens = rememberTokens,
            Logger = logger,
            DisconnectPort = transportRegistry,
            Kicked = kicked,
            ServerLifecycle = lifecycle,
            StopCountdown = countdown,
            ServerStatus = status,
            ServerBackup = backup,
            ModCatalog = modding?.ModCatalog ?? config,
            ModScripts = modding?.Scripts,
            ModScriptContext = modding?.Context,
        });

        SingleplayerControlChannel? controlChannel = options.Singleplayer
            ? new SingleplayerControlChannel(roleTracker, commandDispatcher, logger, world, options.SingleplayerDefaultGameMode)
            : null;
        ParentProcessWatchdog parentWatchdog = new(
            options.ParentPid,
            watchStdinEof: options.Singleplayer,
            shutdownCts,
            onControlLine: controlChannel is not null ? controlChannel.HandleLine : null,
            logger: logger);

        return (commandDispatcher, parentWatchdog);
    }

    internal sealed class ServerLifecyclePort(
        RoleCommandAuthorization authorization,
        GameConfigStore config,
        string rolesConfigPath,
        CancellationTokenSource shutdownCts,
        ILogger logger) : IServerLifecyclePort
    {
        // What fits a chat line; the log has the whole message.
        private const int MaxRefusedLength = 160;

        public (bool Ok, uint ManifestVersion, string Refused) ReloadConfig()
        {
            // Roles are read first and taken over last: both change, or neither does.
            RoleCatalog reloadedRoles;
            try
            {
                reloadedRoles = RoleCatalogLoader.LoadFromFileOrDefault(rolesConfigPath);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException
                or JsonException or ArgumentException or InvalidOperationException)
            {
                logger.LogWarning(ex, "Reload rejected: roles.json. Previous roles and config kept.");
                return (false, config.ManifestVersion, "roles.json");
            }

            try
            {
                _ = config.Reload();
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException)
            {
                logger.LogWarning(ex, "Reload rejected: config. Previous roles and config kept.");
                return (false, config.ManifestVersion, ex.Message.Length > MaxRefusedLength ? ex.Message[..MaxRefusedLength] : ex.Message);
            }

            authorization.UpdateCatalog(reloadedRoles);
            return (true, config.ManifestVersion, string.Empty);
        }

        public void RequestShutdown() => shutdownCts.Cancel();
    }
}
