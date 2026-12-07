// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Parsed command specification received from the server via <c>CommandTreeSync</c> (<c>0x5017</c>, ADR-065).
/// </summary>
/// <param name="Name">Canonical lowercase command verb (without leading slash).</param>
/// <param name="Aliases">Optional command aliases.</param>
/// <param name="Syntax">Usage hint string shown in autocomplete and <c>/help</c>.</param>
public sealed record CommandTreeEntry(string Name, string[] Aliases, string Syntax)
{
    /// <summary>Parses a wire entry formatted as <c>"name|alias1,alias2|syntax"</c>.</summary>
    public static bool TryParse(string? wireEntry, out CommandTreeEntry entry)
    {
        if (string.IsNullOrWhiteSpace(wireEntry))
        {
            entry = default!;
            return false;
        }

        string[] parts = wireEntry.Split('|', 3);
        string name = parts[0].Trim().ToLowerInvariant();
        if (name.Length == 0)
        {
            entry = default!;
            return false;
        }

        string[] aliases = parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1])
            ? parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];
        string syntax = parts.Length >= 3 ? parts[2].Trim() : "/" + name;

        entry = new CommandTreeEntry(name, aliases, syntax);
        return true;
    }
}
