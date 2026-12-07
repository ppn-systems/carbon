// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Structured outcome returned by <see cref="ICommandDispatcher.ExecuteAsync"/> (ADR-065).
/// </summary>
public readonly record struct CommandOutcome(
    CommandFeedbackCode Code,
    bool IsError,
    params string[] Args)
{
    /// <summary>Creates a successful command result.</summary>
    public static CommandOutcome Ok(CommandFeedbackCode code, params string[] args) =>
        new(code, false, args ?? []);

    /// <summary>Creates a failed/denied command result.</summary>
    public static CommandOutcome Fail(CommandFeedbackCode code, params string[] args) =>
        new(code, true, args ?? []);
}
