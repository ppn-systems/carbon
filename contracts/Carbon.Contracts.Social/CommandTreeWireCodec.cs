// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Social;

/// <summary>
/// Single source of truth for encoding and decoding non-prose <see cref="S2C.CommandTreeSync"/> wire entries
/// formatted as <c>"name|alias1,alias2|syntax"</c> (ADR-065).
/// </summary>
public static class CommandTreeWireCodec
{
    /// <summary>Encodes one command descriptor into its wire entry string.</summary>
    public static string Encode(string name, ReadOnlySpan<string> aliases, string syntax)
    {
        string aliasCsv = aliases.IsEmpty ? string.Empty : string.Join(',', aliases.ToArray());
        return $"{name}|{aliasCsv}|{syntax}";
    }

    /// <summary>Decodes one wire entry into canonical name, aliases, and syntax usage hint.</summary>
    public static bool TryDecode(
        string? wireEntry,
        out string name,
        out string[] aliases,
        out string syntax)
    {
        if (string.IsNullOrWhiteSpace(wireEntry))
        {
            name = string.Empty;
            aliases = [];
            syntax = string.Empty;
            return false;
        }

        string[] parts = wireEntry.Split('|', 3);
        name = parts[0].Trim().ToLowerInvariant();
        if (name.Length == 0)
        {
            aliases = [];
            syntax = string.Empty;
            return false;
        }

        if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
        {
            aliases = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 0; i < aliases.Length; i++)
            {
                aliases[i] = aliases[i].ToLowerInvariant();
            }
        }
        else
        {
            aliases = [];
        }
        syntax = parts.Length >= 3 ? parts[2].Trim() : "/" + name;
        return true;
    }
}
