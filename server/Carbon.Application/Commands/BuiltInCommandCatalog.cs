// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Commands;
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
        CommandRegistry? registry = null;
        CommandTreeSynchronizer sync = new(
            () => registry?.Ordered ?? commands,
            deps.Authorization,
            deps.RoleTracker,
            deps.Roster,
            deps.OutboundSink);

        commands.AddRange(new GeneralCommands(() => commands, deps.Authorization, deps.Roster, deps.ChatModeration, deps.World).CreateCommands());
        commands.AddRange(new ModerationCommands(deps.Roster, deps.ChatModeration, deps.World, deps.RoleTracker, deps.Accounts, deps.RememberTokens, deps.DisconnectPort).CreateCommands());
        commands.AddRange(new RoleCommands(deps.Authorization, deps.RoleTracker, deps.Roster, deps.World, deps.Accounts, sync).CreateCommands());
        commands.AddRange(new LifecycleCommands(deps.World, deps.RoleTracker, deps.ServerLifecycle, sync).CreateCommands());
        commands.AddRange(new NavigationCommands(deps.Roster, deps.World, deps.ZoneTransfer ?? deps.World as Carbon.Abstractions.World.IWorldZoneTransferService, deps.World.TileSize).CreateCommands());
        commands.AddRange(new InventoryCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new CombatCommands(deps.Roster, deps.World).CreateCommands());
        commands.AddRange(new EnvironmentCommands(deps.Authorization, deps.World).CreateCommands());

        HashSet<string> reserved = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < commands.Count; i++)
        {
            CommandDescriptor d = commands[i].Descriptor;
            _ = reserved.Add(d.Name);
            for (int a = 0; a < d.Aliases.Length; a++)
            {
                _ = reserved.Add(d.Aliases[a]);
            }
        }

        commands.AddRange(new ModCommands(deps.LoadedMods, deps.ModScripts, deps.ModScriptContext, deps.World, deps.Roster, deps.World.TickRate).CreateCommands(reserved));

        registry = new CommandRegistry(commands);
        CommandRateLimiter rateLimiter = new(deps.Time);
        CommandAuditLogger auditLogger = new(deps.Logger);
        return new CommandDispatcher(registry, rateLimiter, auditLogger, sync, deps.Authorization);
    }
}
