// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;

namespace Carbon.Contracts.Social.Commands;

/// <summary>
/// The written form of a <see cref="CommandShape"/> (ADR-132 D2): <c>=form;form</c>, a form being
/// <c>&lt;name:word|$kind&gt; [name:$kind]</c>. Reserved characters of names and words are escaped with <c>\</c>, so a word
/// is never read as a kind.
/// </summary>
internal static class CommandShapeText
{
    internal const char Marker = '=';

    private const string Reserved = "\\|$<>[];: ";

    private static readonly string[] s_kinds =
    [
        string.Empty, "player", "players", "name", "account", "item", "monster", "effect", "enchantment", "world",
        "destination", "targets", "place", "coordinate", "number", "text",
    ];

    internal static string Write(CommandShape shape)
    {
        StringBuilder text = new();
        _ = text.Append(Marker);
        for (int f = 0; f < shape.Forms.Count; f++)
        {
            if (f > 0)
            {
                _ = text.Append(';');
            }

            IReadOnlyList<CommandArgument> arguments = shape.Forms[f].Arguments;
            for (int a = 0; a < arguments.Count; a++)
            {
                if (a > 0)
                {
                    _ = text.Append(' ');
                }

                WriteArgument(text, arguments[a]);
            }
        }

        return text.ToString();
    }

    /// <summary>Reads what <see cref="Write"/> wrote; any other text gives no shape.</summary>
    internal static bool TryRead(ReadOnlySpan<char> text, out CommandShape? shape)
    {
        shape = null;
        if (text.IsEmpty || text[0] != Marker)
        {
            return false;
        }

        List<CommandForm> forms = [];
        List<CommandArgument> arguments = [];
        int at = 1;
        while (at < text.Length)
        {
            if (text[at] == ';')
            {
                forms.Add(new CommandForm([.. arguments]));
                arguments.Clear();
                at++;
                continue;
            }

            if (arguments.Count > 0)
            {
                if (text[at] != ' ')
                {
                    return false;
                }

                at++;
            }

            if (!TryReadArgument(text, ref at, out CommandArgument? argument))
            {
                return false;
            }

            arguments.Add(argument!);
        }

        forms.Add(new CommandForm([.. arguments]));
        shape = new CommandShape(forms);
        return true;
    }

    private static void WriteArgument(StringBuilder text, CommandArgument argument)
    {
        _ = text.Append(argument.IsOptional ? '[' : '<');
        WriteEscaped(text, argument.Name);
        _ = text.Append(':');
        for (int w = 0; w < argument.Words.Count; w++)
        {
            if (w > 0)
            {
                _ = text.Append('|');
            }

            WriteEscaped(text, argument.Words[w]);
        }

        if (argument.Kind != CommandArgumentKind.None)
        {
            if (argument.Words.Count > 0)
            {
                _ = text.Append('|');
            }

            _ = text.Append('$').Append(s_kinds[(int)argument.Kind]);
        }

        _ = text.Append(argument.IsOptional ? ']' : '>');
    }

    private static void WriteEscaped(StringBuilder text, string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            if (Reserved.Contains(value[i], StringComparison.Ordinal))
            {
                _ = text.Append('\\');
            }

            _ = text.Append(value[i]);
        }
    }

    private static bool TryReadArgument(ReadOnlySpan<char> text, ref int at, out CommandArgument? argument)
    {
        argument = null;
        if (at >= text.Length || (text[at] != '<' && text[at] != '['))
        {
            return false;
        }

        bool optional = text[at] == '[';
        at++;
        if (!TryReadToken(text, ref at, out string name) || name.Length == 0 || at >= text.Length || text[at] != ':')
        {
            return false;
        }

        at++;
        List<string> words = [];
        CommandArgumentKind kind = CommandArgumentKind.None;
        char close = optional ? ']' : '>';
        while (at < text.Length && text[at] != close)
        {
            bool isKind = text[at] == '$';
            if (isKind)
            {
                at++;
            }

            if (!TryReadToken(text, ref at, out string choice) || choice.Length == 0)
            {
                return false;
            }

            if (!isKind)
            {
                words.Add(choice);
            }
            else
            {
                int index = Array.IndexOf(s_kinds, choice);
                if (index <= 0 || kind != CommandArgumentKind.None)
                {
                    return false;
                }

                kind = (CommandArgumentKind)index;
            }

            if (at < text.Length && text[at] == '|')
            {
                at++;
            }
            else
            {
                break;
            }
        }

        if (at >= text.Length || text[at] != close)
        {
            return false;
        }

        at++;
        argument = new CommandArgument(name, optional, kind, [.. words]);
        return true;
    }

    // Reads up to the next unescaped reserved character.
    private static bool TryReadToken(ReadOnlySpan<char> text, ref int at, out string token)
    {
        StringBuilder value = new();
        while (at < text.Length)
        {
            char c = text[at];
            if (c == '\\')
            {
                if (at + 1 >= text.Length)
                {
                    token = string.Empty;
                    return false;
                }

                _ = value.Append(text[at + 1]);
                at += 2;
                continue;
            }

            if (Reserved.Contains(c, StringComparison.Ordinal))
            {
                break;
            }

            _ = value.Append(c);
            at++;
        }

        token = value.ToString();
        return true;
    }
}
