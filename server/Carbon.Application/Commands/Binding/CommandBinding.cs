// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>The arguments of a line, or the answer that refuses it.</summary>
internal readonly record struct CommandBinding(CommandArguments? Arguments, CommandOutcome Refusal)
{
    public static CommandBinding Bound(CommandArguments arguments) => new(arguments, default);

    public static CommandBinding Refused(CommandOutcome refusal) => new(null, refusal);
}
