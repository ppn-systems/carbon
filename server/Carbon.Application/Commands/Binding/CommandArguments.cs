// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Commands;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>What was typed, asked for by name (ADR-132 D4).</summary>
internal sealed class CommandArguments
{
    private readonly Dictionary<string, (string Word, object? Value)> _bound;
    private readonly string _usage;

    public CommandArguments(Dictionary<string, (string Word, object? Value)> bound, string usage, string consoleUsage)
    {
        _bound = bound;
        _usage = usage;
        this.ConsoleUsage = consoleUsage;
    }

    /// <summary>Gets the usage to answer with when the console has to name a player.</summary>
    public string ConsoleUsage { get; }

    public bool Has(string name) => _bound.ContainsKey(name);

    /// <summary>Gets the typed word, or <see langword="null"/> when the argument was left out.</summary>
    public string? Word(string name) => _bound.TryGetValue(name, out (string Word, object? Value) bound) ? bound.Word : null;

    /// <summary>Gets what the reader of the argument made of the word, or <paramref name="fallback"/> when left out.</summary>
    public T ValueOr<T>(string name, T fallback) =>
        _bound.TryGetValue(name, out (string Word, object? Value) bound) && bound.Value is T value ? value : fallback;

    /// <summary>The answer for words that fit the forms and still say nothing that can be done.</summary>
    public CommandOutcome Misused() => CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, _usage);
}
