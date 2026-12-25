// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Commands.Moderation;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.Orders;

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

        CommandBinder binder = new(deps.Roster);
        CommandAuditLogger auditLogger = new(deps.Logger);
        commands.AddRange(new GeneralCommands(() => registry?.Ordered ?? commands, deps.Authorization, deps.Roster, deps.ChatModeration, deps.World, deps.World.TickRate).CreateCommands(binder));
        commands.AddRange(new ModerationCommands(deps.Roster, deps.ChatModeration, deps.World, deps.RoleTracker, deps.Accounts, new AccountBan(deps.Accounts, deps.RememberTokens, deps.World, deps.DisconnectPort), deps.DisconnectPort, auditLogger, deps.Kicked).CreateCommands(binder));
        commands.AddRange(new RoleCommands(deps.Authorization, deps.RoleTracker, deps.Roster, deps.World, deps.Accounts, sync).CreateCommands(binder));
        commands.AddRange(new LifecycleCommands(deps.World, deps.ServerLifecycle, sync, deps.StopCountdown).CreateCommands(binder));
        commands.AddRange(new OperatorCommands(deps.ServerStatus, deps.ServerBackup).CreateCommands(binder));
        commands.AddRange(new NavigationCommands(deps.Roster, deps.World, deps.ZoneTransfer ?? deps.World as Carbon.Abstractions.World.IWorldZoneTransferService, deps.World.TileSize).CreateCommands(binder));
        commands.AddRange(new InventoryCommands(deps.Roster, deps.World).CreateCommands(binder));
        commands.AddRange(new CombatCommands(deps.Roster, deps.World).CreateCommands(binder));
        commands.AddRange(new EnvironmentCommands(deps.Authorization, deps.World, deps.World).CreateCommands(binder));
        commands.AddRange(new ModInspectionCommands(deps.ModCatalog).CreateCommands(binder));

        if (deps.ChatEvidence is { } evidence && deps.Notices is { } notices)
        {
            commands.AddRange(new ReportCommands(evidence, deps.Roster, deps.RoleTracker, notices, deps.Time, deps.Logger).CreateCommands(binder));
        }

        // What writes the whole world to disk can take long on a large one.
        for (int i = 0; i < commands.Count; i++)
        {
            if (commands[i].Descriptor.Name is "save" or "backup")
            {
                commands[i] = new AnnouncedCommand(commands[i], deps.OutboundSink, deps.Time, () => deps.World.CurrentTick);
            }
        }

        List<ISlashCommand> extensionCommands = new ModScriptCommands(deps.ModScripts, deps.ModScriptContext, deps.ModScriptRolls, deps.World, deps.Roster, deps.World.TickRate).CreateCommands();
        registry = new CommandRegistry(commands, extensionCommands);
        CommandRateLimiter rateLimiter = new(deps.Time);
        return new CommandDispatcher(registry, rateLimiter, auditLogger, sync, deps.Authorization);
    }
}
