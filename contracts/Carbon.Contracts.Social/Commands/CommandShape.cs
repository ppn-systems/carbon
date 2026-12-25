// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Contracts.Social.Commands;

/// <summary>What a slash command takes: the one description the server reads and the client completes (ADR-132).</summary>
/// <param name="Forms">The forms of the command; at least one.</param>
public sealed record CommandShape(IReadOnlyList<CommandForm> Forms)
{
    /// <summary>Gets the shape of a command that takes nothing.</summary>
    public static CommandShape Bare { get; } = new([new CommandForm([])]);
}
