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

    private static void Write(StringBuilder text, string verb, CommandForm form, IReadOnlyCollection<string>? required)
    {
        _ = text.Append('/').Append(verb);
        for (int a = 0; a < form.Arguments.Count; a++)
        {
            CommandArgument argument = form.Arguments[a];
            bool optional = argument.IsOptional && !Contains(required, argument.Name);
            _ = text.Append(' ');
            if (argument.IsKeyword && !optional)
            {
                _ = text.Append(argument.Words[0]);
                continue;
            }

            _ = text.Append(optional ? '[' : '<');
            WriteLabel(text, argument);
            _ = text.Append(optional ? ']' : '>');
        }
    }

    private static void WriteLabel(StringBuilder text, CommandArgument argument)
    {
        if (argument.Kind == CommandArgumentKind.None)
        {
            if (argument.Words.Count is > 0 and <= MaxWordsAlone)
            {
                _ = text.AppendJoin('|', argument.Words);
                return;
            }

            _ = text.Append(argument.Name);
            return;
        }

        _ = text.Append(argument.Name);
        if (argument.Words.Count is > 0 and <= MaxWordsBesideKind)
        {
            _ = text.Append('|').AppendJoin('|', argument.Words);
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
