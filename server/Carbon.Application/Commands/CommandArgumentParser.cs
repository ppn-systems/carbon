// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps;

namespace Carbon.Application.Commands;

/// <summary>
/// Shared argument parsing and formatting routines used by slash command handlers (ADR-065).
/// </summary>
public static class CommandArgumentParser
{
    /// <summary>Checks whether <paramref name="worldId"/> matches one of the hosted world identifiers.</summary>
    public static bool IsKnownWorldId(IWorldAdminService world, string worldId)
    {
        ArgumentNullException.ThrowIfNull(world);
        IReadOnlyList<string> ids = world.WorldIds;
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i], worldId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Parses a boolean toggle (<c>on|off|true|false|1|0</c>).</summary>
    public static bool TryParseToggle(string raw, out bool value)
    {
        if (string.Equals(raw, "on", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "1", StringComparison.Ordinal))
        {
            value = true;
            return true;
        }

        if (string.Equals(raw, "off", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "0", StringComparison.Ordinal))
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }

    /// <summary>Parses a named time-of-day or numeric hour (<c>day|noon|sunset|dusk|night|midnight</c>).</summary>
    public static bool TryParseHour(string raw, out float hour)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            hour = 0f;
            return false;
        }

        switch (raw.Trim().ToLowerInvariant())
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
                hour = 0f;
                return true;
            default:
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out hour) && float.IsFinite(hour))
                {
                    return true;
                }

                hour = 0f;
                return false;
        }
    }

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

    /// <summary>Formats a floating-point hour value into zero-padded <c>HH:mm</c>.</summary>
    public static string FormatHourClock(string rawHour)
    {
        if (!float.TryParse(rawHour, NumberStyles.Float, CultureInfo.InvariantCulture, out float hour))
        {
            return rawHour;
        }

        float normalized = ((hour % 24f) + 24f) % 24f;
        int wholeHour = (int)MathF.Floor(normalized);
        int mins = (int)MathF.Floor((normalized - wholeHour) * 60f);
        return string.Create(CultureInfo.InvariantCulture, $"{wholeHour:00}:{mins:00}");
    }

    /// <summary>Parses a moon phase name, alias (<c>full|half|crescent|new|auto|0..7</c>), or index into an encoded wire byte.</summary>
    public static bool TryParseMoonPhase(string raw, out byte phaseOrAuto)
    {
        phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.AutoMoonPhase;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string normalized = raw.Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "auto":
            case "natural":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.AutoMoonPhase;
                return true;
            case "full":
            case "full_moon":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.FullMoon);
                return true;
            case "waning_gibbous":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.WaningGibbous);
                return true;
            case "last_quarter":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.LastQuarter);
                return true;
            case "waning_crescent":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.WaningCrescent);
                return true;
            case "new":
            case "new_moon":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.NewMoon);
                return true;
            case "crescent":
            case "waxing_crescent":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.WaxingCrescent);
                return true;
            case "half":
            case "first_quarter":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.FirstQuarter);
                return true;
            case "waxing_gibbous":
                phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride(MoonPhase.WaxingGibbous);
                return true;
            default:
                if (byte.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte idx) && idx < 8)
                {
                    phaseOrAuto = Contracts.Maps.S2C.WorldEnvironmentSync.EncodeMoonPhaseOverride((MoonPhase)idx);
                    return true;
                }

                return false;
        }
    }

    /// <summary>Parses a night world event name (<c>bloodmoon|blood_moon|clear|none|off</c>).</summary>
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
