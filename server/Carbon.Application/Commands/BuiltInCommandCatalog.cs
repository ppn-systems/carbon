// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Commands.BuiltIn;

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

        List<ISlashCommand> commands = new(37);
        CommandRegistry? registry = null;
        CommandTreeSynchronizer sync = new(
            () => registry?.Ordered ?? commands,
            deps.Authorization,
            deps.RoleTracker,
            deps.Roster,
            deps.OutboundSink);

        commands.AddRange(new GeneralCommands(() => registry?.Ordered ?? commands, deps.Authorization, deps.Roster, deps.ChatModeration, deps.World, deps.World.TickRate).CreateCommands());
        commands.AddRange(new ModerationCommands(deps.Roster, deps.ChatModeration, deps.World, deps.RoleTracker, deps.Accounts, deps.RememberTokens, deps.DisconnectPort, deps.Kicked).CreateCommands());
        commands.AddRange(new RoleCommands(deps.Authorization, deps.RoleTracker, deps.Roster, deps.World, deps.Accounts, sync).CreateCommands());
        commands.AddRange(new LifecycleCommands(deps.World, deps.RoleTracker, deps.ServerLifecycle, sync, deps.StopCountdown).CreateCommands());
        commands.AddRange(new OperatorCommands(deps.ServerStatus, deps.ServerBackup).CreateCommands());
        commands.AddRange(new NavigationCommands(deps.Roster, deps.World, deps.ZoneTransfer ?? deps.World as Carbon.Abstractions.World.IWorldZoneTransferService, deps.World.TileSize).CreateCommands());
        commands.AddRange(new InventoryCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new CombatCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new EnvironmentCommands(deps.Authorization, deps.World, deps.World).CreateCommands());
        commands.AddRange(new ModInspectionCommands(deps.ModCatalog).CreateCommands());

        if (deps.ChatEvidence is { } evidence && deps.Notices is { } notices)
        {
            commands.AddRange(new ReportCommands(evidence, deps.Roster, deps.RoleTracker, notices, deps.Time, deps.Logger).CreateCommands());
        }

        List<ISlashCommand> extensionCommands = new ModScriptCommands(deps.ModScripts, deps.ModScriptContext, deps.World, deps.Roster, deps.World.TickRate).CreateCommands();
        registry = new CommandRegistry(commands, extensionCommands);
        CommandRateLimiter rateLimiter = new(deps.Time);
        CommandAuditLogger auditLogger = new(deps.Logger);
        return new CommandDispatcher(registry, rateLimiter, auditLogger, sync, deps.Authorization);
    }
}
