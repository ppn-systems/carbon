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
}
