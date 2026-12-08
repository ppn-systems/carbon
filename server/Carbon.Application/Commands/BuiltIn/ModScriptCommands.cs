// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Registers declarative <c>on_command</c> slash commands declared by loaded community mod scripts and delegates
/// execution to <see cref="ModScriptCommandExecutor"/> (ADR-069).
/// </summary>
public sealed class ModScriptCommands
{
    private readonly IScriptRuntime? _modScripts;
    private readonly ModScriptCommandExecutor? _executor;

    /// <summary>Initializes a new instance of the <see cref="ModScriptCommands"/> class.</summary>
    public ModScriptCommands(
        IScriptRuntime? modScripts,
        IScriptContext? modScriptContext,
        IWorldAdminService? world,
        IOnlinePlayerRoster? roster = null,
        ushort tickRate = 30)
    {
        _modScripts = modScripts;
        _executor = modScripts is not null && modScriptContext is not null
            ? new ModScriptCommandExecutor(modScripts, modScriptContext, world, roster, tickRate)
            : null;
    }

    /// <summary>Creates slash command handlers for every valid <c>on_command</c> rule declared by mods.</summary>
    public List<ISlashCommand> CreateCommands()
    {
        if (_modScripts is null || _executor is null)
        {
            return [];
        }

        IReadOnlyList<ScriptCommandDefinition> regs = _modScripts.RegisteredCommands;
        List<ISlashCommand> list = new(regs.Count);
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < regs.Count; i++)
        {
            ScriptCommandDefinition reg = regs[i];
            if (string.IsNullOrWhiteSpace(reg.Command) || !seen.Add(reg.Command))
            {
                continue;
            }

            string permission = string.IsNullOrWhiteSpace(reg.RequiredPermission)
                ? CommandPermissions.Mods
                : reg.RequiredPermission;
            CommandDescriptor desc = new(reg.Command, [], reg.Description, permission);
            string commandName = reg.Command;
            ModScriptCommandExecutor executor = _executor;
            list.Add(new DelegateSlashCommand(desc, (inv, _) => Task.FromResult(executor.Execute(commandName, inv))));
        }

        return list;
    }
}
