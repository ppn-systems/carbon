// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Commands.Handlers;

namespace Carbon.Application.Commands;

/// <summary>
/// Composition factory wiring all built-in slash command handler groups into a <see cref="CommandDispatcher"/> (ADR-065).
/// </summary>
public static class BuiltInCommandCatalog
{
    /// <summary>Builds the built-in slash commands and returns a fully wired <see cref="CommandDispatcher"/>.</summary>
    public static CommandDispatcher CreateDispatcher(BuiltInCommandDependencies deps)
    {
        ArgumentNullException.ThrowIfNull(deps);

        List<ISlashCommand> commands = new(36);
        CommandTreeSynchronizer? sync = null;

        commands.AddRange(new GeneralCommands(() => commands, deps.Authorization, deps.Roster, deps.ChatModeration, deps.World).CreateCommands());
        commands.AddRange(new ModerationCommands(deps.Roster, deps.ChatModeration, deps.World, deps.RoleTracker, deps.Accounts, deps.RememberTokens, deps.DisconnectConnection).CreateCommands());
        commands.AddRange(new RoleCommands(deps.Authorization, deps.RoleTracker, deps.Roster, deps.World, deps.Accounts, (connId, name) => sync?.SyncCommandTreeToConnection(connId, name)).CreateCommands());
        commands.AddRange(new LifecycleCommands(deps.World, deps.RoleTracker, deps.ReloadConfig, deps.RequestShutdown, () => sync?.BroadcastCommandTrees()).CreateCommands());
        commands.AddRange(new NavigationCommands(deps.Roster, deps.World, deps.ZoneTransfer ?? deps.World as Carbon.Abstractions.World.IWorldZoneTransferService, deps.World.TileSize).CreateCommands());
        commands.AddRange(new InventoryCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new CombatCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new EnvironmentCommands(deps.Authorization, deps.World).CreateCommands());

        CommandRegistry registry = new(commands);
        sync = new CommandTreeSynchronizer(registry, deps.Authorization, deps.RoleTracker, deps.Roster, deps.OutboundSink);
        CommandRateLimiter rateLimiter = new(deps.Time);
        CommandAuditLogger auditLogger = new(deps.Logger);
        return new CommandDispatcher(registry, rateLimiter, auditLogger, sync, deps.Authorization);
    }
}
