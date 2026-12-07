// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Lightweight <see cref="ISlashCommand"/> adapter used by grouped command handler modules (ADR-065).
/// </summary>
public sealed class DelegateSlashCommand : ISlashCommand
{
    private readonly Func<CommandInvocation, CancellationToken, Task<CommandOutcome>> _handler;

    /// <summary>Initializes a new instance of the <see cref="DelegateSlashCommand"/> class.</summary>
    public DelegateSlashCommand(
        CommandDescriptor descriptor,
        Func<CommandInvocation, CancellationToken, Task<CommandOutcome>> handler)
    {
        this.Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    /// <inheritdoc/>
    public CommandDescriptor Descriptor { get; }

    /// <inheritdoc/>
    public Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct) =>
        _handler(invocation, ct);
}
