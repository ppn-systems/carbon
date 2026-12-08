// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Structured outcome returned by <see cref="ICommandDispatcher.ExecuteAsync"/> (ADR-065).
/// Multi-line responses (<c>/help</c>, selector fan-outs) attach follow-up lines via <see cref="AdditionalLines"/>
/// so commands never couple directly to <see cref="ICommandOutboundSink"/>.
/// </summary>
public readonly record struct CommandOutcome(
    CommandFeedbackCode Code,
    bool IsError,
    params string[] Args)
{
    /// <summary>Gets optional trailing feedback lines emitted after this primary outcome.</summary>
    public IReadOnlyList<CommandOutcome>? AdditionalLines { get; init; }

    /// <summary>Creates a successful command result.</summary>
    public static CommandOutcome Ok(CommandFeedbackCode code, params string[] args) =>
        new(code, false, args ?? []);

    /// <summary>Creates a failed/denied command result.</summary>
    public static CommandOutcome Fail(CommandFeedbackCode code, params string[] args) =>
        new(code, true, args ?? []);

    /// <summary>Returns a copy of this outcome carrying <paramref name="lines"/> as follow-up feedback.</summary>
    public CommandOutcome WithAdditionalLines(IReadOnlyList<CommandOutcome> lines) =>
        this with { AdditionalLines = lines };
}
