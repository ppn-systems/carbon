// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Commands.Parsing;

/// <summary>The words of a switch.</summary>
internal static class SwitchWords
{
    public static IReadOnlyList<string> Offered { get; } = ["on", "off"];

    public static bool TryRead(string word, out bool on)
    {
        on = string.Equals(word, "on", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "1", StringComparison.Ordinal);
        return on ||
            string.Equals(word, "off", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "false", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(word, "0", StringComparison.Ordinal);
    }
}
