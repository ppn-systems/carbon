// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Contracts.Social.Commands;

/// <summary>One argument of a command form: the words it takes, the kind of value it takes, or both (ADR-132).</summary>
/// <param name="Name">What the argument is called in usage texts.</param>
/// <param name="IsOptional">Whether it may be left out.</param>
/// <param name="Kind">The kind of value; <see cref="CommandArgumentKind.None"/> when it takes only words.</param>
/// <param name="Words">The fixed words it takes.</param>
public sealed record CommandArgument(string Name, bool IsOptional, CommandArgumentKind Kind, IReadOnlyList<string> Words)
{
    /// <summary>Gets whether the argument is one fixed word, such as <c>set</c> of <c>/time set</c>.</summary>
    public bool IsKeyword => this.Kind == CommandArgumentKind.None && this.Words.Count == 1;
}
