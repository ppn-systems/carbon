// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Commands.Parsing;

/// <summary>
/// Splits a raw slash-command line into a canonical lowercase verb and quoted arguments (ADR-065).
/// </summary>
public static class CommandTokenizer
{
    /// <summary>Tokenizes <paramref name="rawCommand"/> while honoring quoted strings and <c>\"</c>/<c>\\</c> escapes.</summary>
    public static TokenizedCommand Tokenize(string? rawCommand)
    {
        if (string.IsNullOrWhiteSpace(rawCommand))
        {
            return Without(CommandTokenizeStatus.Empty);
        }

        string trimmed = rawCommand.Trim();
        if (trimmed.Length > ChatLimits.MaxCommandLength)
        {
            return Without(CommandTokenizeStatus.TooLong);
        }

        ReadOnlySpan<char> line = WithoutSlash(trimmed);
        if (line.IsEmpty)
        {
            return Without(CommandTokenizeStatus.Empty);
        }

        List<string> tokens = [];
        return TryReadTokens(line, tokens) ? Command(tokens) : Without(CommandTokenizeStatus.UnclosedQuote);
    }

    private static TokenizedCommand Without(CommandTokenizeStatus status) => new(status, string.Empty, []);

    private static ReadOnlySpan<char> WithoutSlash(string trimmed) =>
        trimmed[0] == '/' ? trimmed.AsSpan(1).TrimStart() : trimmed;

    /// <summary>Splits a line that does not start with whitespace; <see langword="false"/> when a quote is left open.</summary>
    private static bool TryReadTokens(ReadOnlySpan<char> line, List<string> tokens)
    {
        while (!line.IsEmpty)
        {
            if (line[0] != '"')
            {
                tokens.Add(ReadWord(ref line));
            }
            else if (TryReadQuoted(ref line, out string quoted))
            {
                tokens.Add(quoted);
            }
            else
            {
                return false;
            }

            line = line.TrimStart();
        }

        return true;
    }

    private static string ReadWord(ref ReadOnlySpan<char> line)
    {
        int length = 0;
        while (length < line.Length && !char.IsWhiteSpace(line[length]))
        {
            length++;
        }

        string word = line[..length].ToString();
        line = line[length..];
        return word;
    }

    private static bool TryReadQuoted(ref ReadOnlySpan<char> line, out string quoted)
    {
        StringBuilder text = new(32);
        for (int i = 1; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                quoted = text.ToString();
                line = line[(i + 1)..];
                return true;
            }

            if (line[i] == '\\' && i + 1 < line.Length)
            {
                i++;
            }

            _ = text.Append(line[i]);
        }

        quoted = string.Empty;
        return false;
    }

    private static TokenizedCommand Command(List<string> tokens)
    {
        string[] args = new string[tokens.Count - 1];
        tokens.CopyTo(1, args, 0, args.Length);
        return new TokenizedCommand(CommandTokenizeStatus.Ok, tokens[0].ToLowerInvariant(), args);
    }
}
