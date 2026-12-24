// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// <c>/trust &lt;name&gt;</c> and <c>/untrust &lt;name&gt;</c> (ADR-046 D3). They are a building request rather than a chat
/// one, so they are read apart from <see cref="ChatCommand"/>.
/// </summary>
public static class BuildTrustCommand
{
    /// <summary>Reads <paramref name="input"/> as one of the two commands.</summary>
    /// <param name="input">The typed line.</param>
    /// <param name="name">The character named; the whole rest of the line, as a name may hold spaces.</param>
    /// <param name="allow">Whether to grant rather than take back.</param>
    /// <returns><see langword="false"/> for any other line, and for a command without a name.</returns>
    public static bool TryParse(string? input, out string name, out bool allow)
    {
        string text = (input ?? string.Empty).Trim();
        int space = text.IndexOf(' ', StringComparison.Ordinal);
        string verb = space < 0 ? text : text[..space];
        name = space < 0 ? string.Empty : text[(space + 1)..].Trim();
        allow = verb.Equals("/trust", StringComparison.OrdinalIgnoreCase);
        return name.Length > 0 && (allow || verb.Equals("/untrust", StringComparison.OrdinalIgnoreCase));
    }
}
