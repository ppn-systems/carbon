// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.Commands;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Hosting.Configuration;
using Carbon.Hosting.Configuration.Reload;
using Carbon.Hosting.Lifecycle.Singleplayer;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Composition.Commands;

/// <summary>
/// Composes the built-in slash command engine, operational reload/shutdown port, and singleplayer
/// world controls of a server (ADR-065).
/// </summary>
internal static class HostCommandComposition
{
    /// <summary>Creates the server <see cref="CommandDispatcher"/> and the controls of a local world.</summary>
    internal static (CommandDispatcher Dispatcher, LocalWorldControls? Controls) Create(
        CommandSession session,
        CommandWorld game,
        CommandAccounts accounts,
        CommandOperations operations,
        ILogger logger)
    {
        RoleCatalogLoader.BindHotReload(game.Config, accounts.Roles);
        // Guests are told why before the host stops, however it is asked to (ADR-203 D7).
        Action? farewell = session.Network is { } network ? network.Close : null;
        ServerLifecyclePort lifecycle = new(new ConfigReloader(game.Config, logger), session.Stop, farewell);
        CommandDispatcher commandDispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = game.World.Operator,
            Loop = game.World,
            Sessions = game.World,
            ZoneTransfer = game.World.Operator,
            Roster = game.Chat.Roster,
            ChatModeration = game.Chat.Moderator,
            ChatEvidence = game.Evidence,
            Notices = game.Chat.Notices,
            OutboundSink = game.Outbound,
            RoleTracker = accounts.Roles,
            Accounts = accounts.Accounts,
            RememberTokens = accounts.RememberTokens,
            Logger = logger,
            DisconnectPort = accounts.Transports,
            Kicked = accounts.Kicked,
            ServerLifecycle = lifecycle,
            StopCountdown = operations.Countdown,
            ServerStatus = operations.Status,
            ServerBackup = operations.Backup,
            ModCatalog = game.Modding.ModCatalog,
            ModScripts = game.Modding.Scripts,
            ModScriptContext = game.Modding.Context,
            ModScriptRolls = game.Modding.Rolls,
        });

        LocalWorldControls? controls = session.Singleplayer is { } local
            ? new LocalWorldControls(
                accounts.Roles, commandDispatcher, logger, game.World.Operator,
                new SidecarWorldTerms(local.GameMode, CheatsNever: !local.Rules.AllowsCheats), session.Pause, session.Network)
            : null;

        return (commandDispatcher, controls);
    }

    internal sealed class ServerLifecyclePort(ConfigReloader reloader, CancellationTokenSource shutdownCts, Action? beforeStop = null)
        : IServerLifecyclePort
    {
        // What fits a chat line; the log has the whole message.
        private const int MaxRefusedLength = 160;

        public (bool Ok, uint ManifestVersion, string Refused) ReloadConfig()
        {
            ConfigReloadOutcome result = reloader.Reload();
            if (result.Refusal is not { } refusal)
            {
                return (true, result.Change.ManifestVersion, string.Empty);
            }

            string refused = $"{refusal.File}: {refusal.Reason}";
            return (false, result.Change.ManifestVersion, refused.Length > MaxRefusedLength ? refused[..MaxRefusedLength] : refused);
        }

        public void RequestShutdown()
        {
            beforeStop?.Invoke();
            shutdownCts.Cancel();
        }
    }
}
