// Copyright (c) 2026 PPN Systems. All rights reserved.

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
        SingleplayerSettings? singleplayer,
        int? parentPid,
        WorldDirectory world,
        ChatParts chat,
        ICommandOutboundSink outboundSink,
        RoleCommandAuthorization authorization,
        ConnectionRoleTracker roleTracker,
        IAccountStore accounts,
        IRememberTokenStore rememberTokens,
        SessionTransportRegistry transportRegistry,
        GameConfigStore config,
        CancellationTokenSource shutdownCts,
        ILogger logger,
        HostModdingRuntime? modding = null,
        KickedAccounts? kicked = null,
        StopCountdown? countdown = null,
        IServerStatusPort? status = null,
        IServerBackupPort? backup = null,
        IChatEvidence? evidence = null)
    {
        RoleCatalogLoader.BindHotReload(config, authorization, roleTracker);
        ServerLifecyclePort lifecycle = new(new ConfigReloader(config, logger), shutdownCts);
        CommandDispatcher commandDispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Loop = world,
            Sessions = world,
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
            ModScriptRolls = modding?.Rolls,
        });

        SingleplayerControlChannel? controlChannel = singleplayer is not null
            ? new SingleplayerControlChannel(roleTracker, commandDispatcher, logger, world, singleplayer.GameMode)
            : null;
        ParentProcessWatchdog parentWatchdog = new(
            parentPid,
            watchStdinEof: singleplayer is not null,
            shutdownCts,
            onControlLine: controlChannel is not null ? controlChannel.HandleLine : null,
            logger: logger);

        return (commandDispatcher, parentWatchdog);
    }

    internal sealed class ServerLifecyclePort(ConfigReloader reloader, CancellationTokenSource shutdownCts) : IServerLifecyclePort
    {
        // What fits a chat line; the log has the whole message.
        private const int MaxRefusedLength = 160;

        public (bool Ok, uint ManifestVersion, string Refused) ReloadConfig()
        {
            ConfigReloadResult result = reloader.Reload();
            if (result.Refusal is not { } refusal)
            {
                return (true, result.Outcome.ManifestVersion, string.Empty);
            }

            string refused = $"{refusal.File}: {refusal.Reason}";
            return (false, result.Outcome.ManifestVersion, refused.Length > MaxRefusedLength ? refused[..MaxRefusedLength] : refused);
        }

        public void RequestShutdown() => shutdownCts.Cancel();
    }
}
