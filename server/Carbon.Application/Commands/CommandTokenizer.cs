// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text;
using Carbon.Contracts.Social;

namespace Carbon.Application.Commands;

/// <summary>
/// Splits a raw slash-command line into a canonical lowercase verb and quoted arguments (ADR-065).
/// </summary>
public static class CommandTokenizer
{
    /// <summary>Tokenizes <paramref name="rawCommand"/> while honoring quoted strings and <c>\"</c>/<c>\\</c> escapes.</summary>
    public static CommandTokenizeStatus Tokenize(string? rawCommand, out string verb, out string[] args)
    {
        verb = string.Empty;
        args = [];
        if (string.IsNullOrWhiteSpace(rawCommand))
        {
            return CommandTokenizeStatus.Empty;
        }

        string trimmed = rawCommand.Trim();
        if (trimmed.Length > ChatLimits.MaxCommandLength)
        {
            return CommandTokenizeStatus.TooLong;
        }

        ReadOnlySpan<char> span = trimmed.AsSpan();
        if (span[0] == '/')
        {
            span = span[1..].TrimStart();
        }

        if (span.IsEmpty)
        {
            return CommandTokenizeStatus.Empty;
        }

        List<string> tokens = [];
        StringBuilder current = new(32);
        int i = 0;
        while (i < span.Length)
        {
            while (i < span.Length && char.IsWhiteSpace(span[i]))
            {
                i++;
            }

            if (i >= span.Length)
            {
                break;
            }

            _ = current.Clear();
            if (span[i] == '"')
            {
                i++;
                bool closed = false;
                while (i < span.Length)
                {
                    char c = span[i++];
                    if (c == '\\' && i < span.Length)
                    {
                        _ = current.Append(span[i++]);
                        continue;
                    }

                    if (c == '"')
                    {
                        closed = true;
                        break;
                    }

                    _ = current.Append(c);
                }

                if (!closed)
                {
                    return CommandTokenizeStatus.UnclosedQuote;
                }

                tokens.Add(current.ToString());
            }
            else
            {
                while (i < span.Length && !char.IsWhiteSpace(span[i]))
                {
                    _ = current.Append(span[i++]);
                }

                tokens.Add(current.ToString());
            }
        }

        if (tokens.Count == 0)
        {
            return CommandTokenizeStatus.Empty;
        }

        verb = tokens[0].ToLowerInvariant();
        if (tokens.Count == 1)
        {
            args = [];
            return CommandTokenizeStatus.Ok;
        }

        args = new string[tokens.Count - 1];
        for (int t = 1; t < tokens.Count; t++)
        {
            args[t - 1] = tokens[t];
        }

        return CommandTokenizeStatus.Ok;
    }
}
