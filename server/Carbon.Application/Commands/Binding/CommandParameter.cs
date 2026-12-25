// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>One argument as a server command declares it: what the client is told of it and how it is read.</summary>
internal sealed record CommandParameter(string Name, bool IsOptional, CommandArgumentKind Kind)
{
    /// <summary>Gets the words to offer.</summary>
    public IReadOnlyList<string> Words { get; init; } = [];

    /// <summary>Gets the words to offer when they are known only as the tree is built.</summary>
    public Func<IReadOnlyList<string>>? LiveWords { get; init; }

    /// <summary>Gets how a word is read; without a reader any word is taken.</summary>
    public ArgumentReader? Reader { get; init; }

    /// <summary>Gets whether this is the player the command acts on, the caller when left out.</summary>
    public bool IsSelf { get; init; }

    /// <summary>Gets whether the argument is one fixed word.</summary>
    public bool IsKeyword => this.Kind == CommandArgumentKind.None && this.LiveWords is null && this.Words.Count == 1;

    /// <summary>Gets the argument as the shape describes it.</summary>
    public CommandArgument Describe() => new(this.Name, this.IsOptional, this.Kind, this.LiveWords?.Invoke() ?? this.Words);

    /// <summary>The player the command acts on: left out, the caller.</summary>
    public static CommandParameter Self(CommandArgumentKind kind = CommandArgumentKind.Players) =>
        new("player", IsOptional: true, kind) { IsSelf = true };

    /// <summary>One fixed word.</summary>
    public static CommandParameter Keyword(string name, string word, bool optional = false) =>
        new(name, optional, CommandArgumentKind.None) { Words = [word] };

    /// <summary>An argument that must be typed.</summary>
    public static CommandParameter Required(string name, CommandArgumentKind kind, ArgumentReader? reader = null) =>
        new(name, IsOptional: false, kind) { Reader = reader };

    /// <summary>An argument that may be left out.</summary>
    public static CommandParameter Optional(string name, CommandArgumentKind kind, ArgumentReader? reader = null) =>
        new(name, IsOptional: true, kind) { Reader = reader };
}
