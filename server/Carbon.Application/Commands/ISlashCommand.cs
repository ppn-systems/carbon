// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Single authoritative slash command unit pairing metadata with typed dependency execution (ADR-065).
/// </summary>
public interface ISlashCommand
{
    /// <summary>Gets the command metadata, syntax, aliases, and required permission node.</summary>
    CommandDescriptor Descriptor { get; }

    /// <summary>Executes the command for an authorized <paramref name="invocation"/>.</summary>
    Task<CommandOutcome> ExecuteAsync(CommandInvocation invocation, CancellationToken ct);
}
