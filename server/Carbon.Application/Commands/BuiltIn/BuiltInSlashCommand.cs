// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Application.Commands.Binding;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>A command of the server: its grammar is read by the binder and its body gets what was typed, by name.</summary>
internal sealed class BuiltInSlashCommand : ISlashCommand
{
    private readonly CommandGrammar _grammar;
    private readonly CommandBinder _binder;
    private readonly Func<CommandInvocation, CommandArguments, CancellationToken, Task<CommandOutcome>> _body;
    private readonly CommandDescriptor _descriptor;
    private readonly SubcommandPermission? _subcommands;

    public BuiltInSlashCommand(
        CommandBinder binder,
        string name,
        string permissionNode,
        CommandGrammar grammar,
        Func<CommandInvocation, CommandArguments, CancellationToken, Task<CommandOutcome>> body,
        ImmutableArray<string> aliases = default,
        bool allowConsole = true,
        SubcommandPermission? subcommands = null)
    {
        _binder = binder ?? throw new ArgumentNullException(nameof(binder));
        _grammar = grammar ?? throw new ArgumentNullException(nameof(grammar));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _subcommands = subcommands;
        _descriptor = new CommandDescriptor(
            name, aliases.IsDefault ? [] : aliases, grammar.Shape, permissionNode, allowConsole);
    }

    // The words of a shape that are known only now (the role names) are read again each time the tree is built.
    public CommandDescriptor Descriptor =>
        ReferenceEquals(_grammar.Shape, _descriptor.Shape)
            ? _descriptor
            : new CommandDescriptor(
                _descriptor.Name, _descriptor.Aliases, _grammar.Shape, _descriptor.PermissionNode, _descriptor.AllowConsole);

    public Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (_subcommands?.Refuse(invocation) is { } refusal)
        {
            return Task.FromResult(refusal);
        }

        CommandBinding binding = _binder.Bind(_descriptor.Name, _grammar, invocation);
        return binding.Arguments is { } arguments ? _body(invocation, arguments, ct) : Task.FromResult(binding.Refusal);
    }
}
