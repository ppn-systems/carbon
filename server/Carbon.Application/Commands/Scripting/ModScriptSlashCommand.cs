// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Scripting;

/// <summary>A command a mod's script declares: it has a description and takes the words as they are typed.</summary>
internal sealed class ModScriptSlashCommand : ISlashCommand
{
    private readonly ModScriptCommandExecutor _executor;

    public ModScriptSlashCommand(ModScriptCommandExecutor executor, ScriptCommandDefinition command)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        ArgumentNullException.ThrowIfNull(command);
        ImmutableArray<string> nodes = [.. command.RequiredPermissions.Select(PermissionNodeOf).Distinct(StringComparer.Ordinal)];
        this.Descriptor = new CommandDescriptor(command.Command, [], CommandShape.Bare, nodes[0])
        {
            Note = command.Description,
            OtherPermissionNodes = nodes.RemoveAt(0),
        };
    }

    /// <summary>The node a rule's permission stands for: a rule that names none is for everyone who may see the mods.</summary>
    public static string PermissionNodeOf(string requiredPermission) =>
        string.IsNullOrWhiteSpace(requiredPermission) ? CommandPermissions.Mods : requiredPermission;

    public CommandDescriptor Descriptor { get; }

    public Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct) =>
        Task.FromResult(_executor.Execute(this.Descriptor.Name, invocation));
}
