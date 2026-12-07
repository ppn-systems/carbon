// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// Parsed command specification received from the server via <c>CommandTreeSync</c> (<c>0x5017</c>, ADR-065).
/// Precomputes display strings lazily so per-keystroke autocomplete avoids string allocations.
/// </summary>
/// <param name="Name">Canonical lowercase command verb (without leading slash).</param>
/// <param name="Aliases">Optional command aliases.</param>
/// <param name="Syntax">Usage hint string shown in autocomplete and <c>/help</c>.</param>
public sealed record CommandTreeEntry(string Name, string[] Aliases, string Syntax)
{
    private string? _displayText;
    private string? _argsHint;

    /// <summary>Gets the canonical slash-prefixed verb (<c>"/name"</c>).</summary>
    public string DisplayText => _displayText ??= "/" + this.Name;

    /// <summary>Gets the precomputed argument tail extracted from <see cref="Syntax"/>.</summary>
    public string ArgsHint => _argsHint ??= StripLeadingVerb(this.Name.AsSpan(), this.Syntax);

    /// <summary>Parses a wire entry formatted as <c>"name|alias1,alias2|syntax"</c>.</summary>
    public static bool TryParse(string? wireEntry, out CommandTreeEntry entry)
    {
        if (!CommandTreeWireCodec.TryDecode(wireEntry, out string name, out string[] aliases, out string syntax))
        {
            entry = default!;
            return false;
        }

        entry = new CommandTreeEntry(name, aliases, syntax);
        return true;
    }

    /// <summary>Strips a leading <c>/verb</c> prefix from <paramref name="syntax"/> when present.</summary>
    public static string StripLeadingVerb(ReadOnlySpan<char> verb, string syntax)
    {
        if (string.IsNullOrWhiteSpace(syntax))
        {
            return string.Empty;
        }

        ReadOnlySpan<char> trimmed = syntax.AsSpan().Trim();
        if (trimmed.Length > 0 && trimmed[0] == '/')
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.StartsWith(verb, StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[verb.Length..];
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            if (char.IsWhiteSpace(trimmed[0]))
            {
                return trimmed.TrimStart().ToString();
            }
        }

        return syntax;
    }
}
