// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;

namespace Carbon.Application.Commands.Parsing;

/// <summary>The words of a time of day.</summary>
internal static class TimeOfDayWords
{
    public static IReadOnlyList<string> Offered { get; } = ["day", "noon", "sunset", "night", "midnight"];

    /// <summary>Reads a named time of day or a numeric hour.</summary>
    public static bool TryRead(string word, out float hour)
    {
        hour = 0f;
        if (string.IsNullOrWhiteSpace(word))
        {
            return false;
        }

        switch (word.Trim().ToLowerInvariant())
        {
            case "day":
            case "morning":
                hour = 6f;
                return true;
            case "noon":
                hour = 12f;
                return true;
            case "sunset":
            case "dusk":
                hour = 18f;
                return true;
            case "night":
                hour = 20f;
                return true;
            case "midnight":
                return true;
            default:
                if (float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out hour) && float.IsFinite(hour))
                {
                    return true;
                }

                hour = 0f;
                return false;
        }
    }
}
