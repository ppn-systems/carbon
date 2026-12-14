// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Formatting;

/// <summary>
/// Formats uncapped Power (SM), Potential (TN), and training durations for HUD badges and modals (ADR-080).
/// </summary>
public static class PowerNumberFormatter
{
    /// <summary>Formats large SM/TN values compactly (<c>950</c>, <c>12.5K</c>, <c>3.42M</c>, <c>1.85B</c>, <c>12.4T</c>).</summary>
    public static string FormatCompact(ulong value)
    {
        if (value < 1_000UL)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        if (value < 1_000_000UL)
        {
            return (value / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";
        }

        if (value < 1_000_000_000UL)
        {
            return (value / 1_000_000.0).ToString("0.##", CultureInfo.InvariantCulture) + "M";
        }

        if (value < 1_000_000_000_000UL)
        {
            return (value / 1_000_000_000.0).ToString("0.##", CultureInfo.InvariantCulture) + "B";
        }

        return (value / 1_000_000_000_000.0).ToString("0.##", CultureInfo.InvariantCulture) + "T";
    }

    /// <summary>Formats an exact grouped integer (<c>1,250,000</c>).</summary>
    public static string FormatExact(ulong value) =>
        value.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Formats a remaining training duration in seconds into a compact human-readable string.</summary>
    public static string FormatDuration(int totalSeconds)
    {
        int clamped = Math.Max(0, totalSeconds);
        int hours = clamped / 3600;
        int minutes = clamped % 3600 / 60;
        int seconds = clamped % 60;

        if (hours > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{hours}h {minutes:D2}m");
        }

        if (minutes > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes}m {seconds:D2}s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{seconds}s");
    }
}
