// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Binding;

/// <summary>The forms of one server command and the rules that pick between them (ADR-132).</summary>
internal sealed class CommandGrammar
{
    private readonly CommandShape? _fixedShape;

    public CommandGrammar(params CommandParameter[][] forms)
    {
        this.Forms = forms is { Length: > 0 } ? forms : [[]];
        foreach (CommandParameter[] form in this.Forms)
        {
            foreach (CommandParameter parameter in form)
            {
                if (parameter.LiveWords is not null)
                {
                    return;
                }
            }
        }

        _fixedShape = this.Describe();
    }

    /// <summary>Gets the grammar of a command that takes nothing.</summary>
    public static CommandGrammar Bare { get; } = new();

    public IReadOnlyList<CommandParameter[]> Forms { get; }

    /// <summary>
    /// Gets whether a first word that names an online player is always the target, as for <c>/effect</c>; elsewhere the
    /// words after it decide.
    /// </summary>
    public bool TargetWhenOnline { get; init; }

    /// <summary>Gets the permission a first word needs beyond the command's own, with the label of its refusal.</summary>
    public Func<string, (string Node, string Label)?>? Guard { get; init; }

    public CommandShape Shape => _fixedShape ?? this.Describe();

    private CommandShape Describe()
    {
        CommandForm[] forms = new CommandForm[this.Forms.Count];
        for (int f = 0; f < forms.Length; f++)
        {
            CommandArgument[] arguments = new CommandArgument[this.Forms[f].Length];
            for (int a = 0; a < arguments.Length; a++)
            {
                arguments[a] = this.Forms[f][a].Describe();
            }

            forms[f] = new CommandForm(arguments);
        }

        return new CommandShape(forms);
    }
}
