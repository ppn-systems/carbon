// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Commands;

/// <summary>
/// Immutable execution context passed to an <see cref="ISlashCommand"/> after tokenization, rate limiting,
/// and RBAC authorization succeed (ADR-065).
/// </summary>
public sealed class CommandInvocation
{
    /// <summary>Initializes a new instance of the <see cref="CommandInvocation"/> class.</summary>
    public CommandInvocation(CommandCaller caller, string verb, string[] args, string rawText)
    {
        this.Caller = caller ?? throw new ArgumentNullException(nameof(caller));
        this.Verb = verb ?? string.Empty;
        this.Args = args ?? [];
        this.RawText = rawText ?? string.Empty;
    }

    /// <summary>Gets the validated caller identity and RBAC role.</summary>
    public CommandCaller Caller { get; }

    /// <summary>Gets the canonical or alias verb typed by the caller.</summary>
    public string Verb { get; }

    /// <summary>Gets the parsed command arguments.</summary>
    public string[] Args { get; }

    /// <summary>Gets the unparsed raw command string for audit logging or reason slices.</summary>
    public string RawText { get; }
}
