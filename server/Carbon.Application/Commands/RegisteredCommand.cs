// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Pairs a <see cref="CommandDescriptor"/> with its async execution delegate inside <see cref="CommandDispatcher"/> (ADR-065).
/// </summary>
public sealed class RegisteredCommand
{
    /// <summary>Initializes a new instance of the <see cref="RegisteredCommand"/> class.</summary>
    public RegisteredCommand(
        CommandDescriptor descriptor,
        Func<CommandExecutionContext, CancellationToken, Task<CommandOutcome>> executeAsync)
    {
        this.Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
        this.ExecuteAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));
    }

    /// <summary>Gets the command metadata and RBAC permission node.</summary>
    public CommandDescriptor Descriptor { get; }

    /// <summary>Gets the handler delegate invoked after RBAC and rate-limit validation.</summary>
    public Func<CommandExecutionContext, CancellationToken, Task<CommandOutcome>> ExecuteAsync { get; }
}
