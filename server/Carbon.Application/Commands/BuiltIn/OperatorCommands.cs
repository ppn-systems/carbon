// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;
using Carbon.Application.Commands.Binding;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>What the person running the server asks of the host itself (<c>/status</c>, <c>/backup</c>).</summary>
public sealed class OperatorCommands
{
    private readonly IServerStatusPort? _status;
    private readonly IServerBackupPort? _backup;

    /// <summary>Initializes a new instance of the <see cref="OperatorCommands"/> class.</summary>
    public OperatorCommands(IServerStatusPort? status, IServerBackupPort? backup)
    {
        _status = status;
        _backup = backup;
    }

    /// <summary>Creates the operator commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "status", CommandPermissions.Status, CommandGrammar.Bare, this.ExecuteStatusAsync),
        new BuiltInSlashCommand(binder, "backup", CommandPermissions.Backup, CommandGrammar.Bare, this.ExecuteBackupAsync),
    ];

    private Task<CommandOutcome> ExecuteStatusAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        IReadOnlyList<string> lines = _status?.DescribeStatus() ?? [];
        if (lines.Count == 0)
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, "status"));
        }

        List<CommandOutcome> more = new(lines.Count - 1);
        for (int i = 1; i < lines.Count; i++)
        {
            more.Add(CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, lines[i]));
        }

        CommandOutcome first = CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, lines[0]);
        return Task.FromResult(more.Count > 0 ? first.WithAdditionalLines(more) : first);
    }

    private async Task<CommandOutcome> ExecuteBackupAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        if (_backup is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, "backup");
        }

        (bool ok, string message) = await _backup.BackupAsync().ConfigureAwait(false);
        return ok
            ? CommandOutcome.Ok(CommandFeedbackCode.ModScriptMessage, message)
            : CommandOutcome.Fail(CommandFeedbackCode.ModScriptMessage, message);
    }
}
