// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Commands.Parsing;

/// <summary>The words of a game mode.</summary>
internal static class GameModeWords
{
    public static IReadOnlyList<string> Offered { get; } = ["survival", "creative"];

    public static bool TryRead(string word, out bool creative)
    {
        creative = Is(word, "creative") || Is(word, "c") || Is(word, "1");
        return creative || Is(word, "survival") || Is(word, "s") || Is(word, "0");
    }

    private static bool Is(string word, string known) => string.Equals(word, known, StringComparison.OrdinalIgnoreCase);
}
