// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;

namespace Carbon.Application.Commands.Parsing;

/// <summary>The words of a moon phase.</summary>
internal static class MoonPhaseWords
{
    public static IReadOnlyList<string> Offered { get; } =
    [
        "query", "auto", "full", "waning_gibbous", "last_quarter", "waning_crescent", "new", "waxing_crescent",
        "first_quarter", "waxing_gibbous",
    ];

    /// <summary>Reads <c>query</c>, a phase by name or index, or <c>auto</c>.</summary>
    public static bool TryRead(string word, out MoonRequest request)
    {
        request = new MoonRequest(IsQuery: false, WorldEnvironmentChangedEvent.AutoMoonPhase);
        if (string.IsNullOrWhiteSpace(word))
        {
            return false;
        }

        string normalized = word.Trim().ToLowerInvariant();
        MoonPhase phase;
        switch (normalized)
        {
            case "query":
                request = request with { IsQuery = true };
                return true;
            case "auto":
            case "natural":
                return true;
            case "full":
            case "full_moon":
                phase = MoonPhase.FullMoon;
                break;
            case "waning_gibbous":
                phase = MoonPhase.WaningGibbous;
                break;
            case "last_quarter":
                phase = MoonPhase.LastQuarter;
                break;
            case "waning_crescent":
                phase = MoonPhase.WaningCrescent;
                break;
            case "new":
            case "new_moon":
                phase = MoonPhase.NewMoon;
                break;
            case "crescent":
            case "waxing_crescent":
                phase = MoonPhase.WaxingCrescent;
                break;
            case "half":
            case "first_quarter":
                phase = MoonPhase.FirstQuarter;
                break;
            case "waxing_gibbous":
                phase = MoonPhase.WaxingGibbous;
                break;
            default:
                if (!byte.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte index) || index >= 8)
                {
                    return false;
                }

                phase = (MoonPhase)index;
                break;
        }

        request = new MoonRequest(IsQuery: false, WorldEnvironmentChangedEvent.EncodeMoonPhaseOverride(phase));
        return true;
    }
}
