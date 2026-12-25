// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;

namespace Carbon.Contracts.Social.Commands;

/// <summary>The usage text for people, derived from a <see cref="CommandShape"/> (ADR-132).</summary>
public static class CommandUsageText
{
    // Past these an argument is called by its name instead of listing its words.
    private const int MaxWordsAlone = 7;
    private const int MaxWordsBesideKind = 2;

    /// <summary>Gets every form of <paramref name="shape"/>, such as <c>/tp [player] &lt;x&gt; &lt;y&gt; | /tp [player] &lt;target&gt;</c>.</summary>
    public static string Of(string verb, CommandShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        StringBuilder text = new();
        for (int f = 0; f < shape.Forms.Count; f++)
        {
            if (f > 0)
            {
                _ = text.Append(" | ");
            }

            Write(text, verb, shape.Forms[f], required: null);
        }

        return text.ToString();
    }

    /// <summary>
    /// Gets one form; the arguments named in <paramref name="required"/> are shown as required, as the console has to
    /// type what a player may leave out.
    /// </summary>
    public static string Of(string verb, CommandForm form, IReadOnlyCollection<string>? required = null)
    {
        ArgumentNullException.ThrowIfNull(form);
        StringBuilder text = new();
        Write(text, verb, form, required);
        return text.ToString();
    }

    /// <summary>
    /// Gets how one argument is written: a fixed word as it is, else <c>&lt;label&gt;</c> or <c>[label]</c>, where the
    /// label lists the words of the argument when they are few enough (ADR-132).
    /// </summary>
    /// <param name="argument">The argument.</param>
    /// <param name="nameOf">What to call it, or its kind, in the language of the reader.</param>
    /// <param name="required">Whether to show an optional argument as one that must be typed.</param>
    public static string Argument(CommandArgument argument, Func<CommandArgument, string> nameOf, bool required = false)
    {
        ArgumentNullException.ThrowIfNull(argument);
        ArgumentNullException.ThrowIfNull(nameOf);
        bool optional = argument.IsOptional && !required;
        if (argument.IsKeyword && !optional)
        {
            return argument.Words[0];
        }

        string label = Label(argument, nameOf);
        return optional ? "[" + label + "]" : "<" + label + ">";
    }

    private static string Label(CommandArgument argument, Func<CommandArgument, string> nameOf)
    {
        int words = argument.Words.Count;
        if (argument.Kind == CommandArgumentKind.None)
        {
            return words is > 0 and <= MaxWordsAlone ? string.Join('|', argument.Words) : nameOf(argument);
        }

        // The words of a number are all there is to tell it by, as the hours of a day.
        if (argument.Kind == CommandArgumentKind.Number && words is > MaxWordsBesideKind and <= MaxWordsAlone)
        {
            return string.Join('|', argument.Words) + "|" + nameOf(argument);
        }

        return words is > 0 and <= MaxWordsBesideKind
            ? nameOf(argument) + "|" + string.Join('|', argument.Words)
            : nameOf(argument);
    }

    private static void Write(StringBuilder text, string verb, CommandForm form, IReadOnlyCollection<string>? required)
    {
        _ = text.Append('/').Append(verb);
        for (int a = 0; a < form.Arguments.Count; a++)
        {
            CommandArgument argument = form.Arguments[a];
            _ = text.Append(' ').Append(Argument(argument, static named => named.Name, Contains(required, argument.Name)));
        }
    }

    private static bool Contains(IReadOnlyCollection<string>? names, string name)
    {
        if (names is not null)
        {
            foreach (string known in names)
            {
                if (string.Equals(known, name, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
