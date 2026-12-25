// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands;

/// <summary>A command a mod's script declares: it has a description and takes the words as they are typed.</summary>
internal sealed class ModScriptSlashCommand : ISlashCommand
{
    private readonly ModScriptCommandExecutor _executor;

    public ModScriptSlashCommand(ModScriptCommandExecutor executor, string name, string description, string permissionNode)
    {
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        this.Descriptor = new CommandDescriptor(name, [], CommandShape.Bare, permissionNode) { Note = description };
    }

    public CommandDescriptor Descriptor { get; }

    public Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct) =>
        Task.FromResult(_executor.Execute(this.Descriptor.Name, invocation));
}
