// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Environment;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Domain parsers for weather and night event identifiers shared across commands and mod scripts (ADR-065, ADR-069).
/// </summary>
public static class WorldEnvironmentParser
{
    /// <summary>Gets the weather names to offer; <see cref="TryParseWeather"/> takes each of them.</summary>
    public static IReadOnlyList<string> WeatherWords { get; } = ["clear", "rain", "thunder"];

    /// <summary>Gets the night event names to offer; <see cref="TryParseNightEvent"/> takes each of them.</summary>
    public static IReadOnlyList<string> NightEventWords { get; } = ["bloodmoon", "clear"];

    /// <summary>Parses a weather name (<c>clear|rain|thunder|storm</c>).</summary>
    public static bool TryParseWeather(string raw, out WeatherKind weather)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            weather = WeatherKind.Clear;
            return false;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "clear":
                weather = WeatherKind.Clear;
                return true;
            case "rain":
                weather = WeatherKind.Rain;
                return true;
            case "thunder":
            case "storm":
                weather = WeatherKind.Thunder;
                return true;
            default:
                weather = WeatherKind.Clear;
                return false;
        }
    }

    /// <summary>Parses a night world event name (<c>bloodmoon|blood_moon|blood|clear|none|off</c>).</summary>
    public static bool TryParseNightEvent(string raw, out NightEventKind kind)
    {
        kind = NightEventKind.None;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "bloodmoon":
            case "blood_moon":
            case "blood":
                kind = NightEventKind.BloodMoon;
                return true;
            case "clear":
            case "none":
            case "off":
                kind = NightEventKind.None;
                return true;
            default:
                return false;
        }
    }
}
