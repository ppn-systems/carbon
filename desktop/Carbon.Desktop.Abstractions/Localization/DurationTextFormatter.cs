// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// Shared client duration formatting helpers so food spoil times, status effect countdowns, and trade restock timers
/// share one consistent rounding and unit-selection policy.
/// </summary>
public static class DurationTextFormatter
{
    /// <summary>Formats <paramref name="seconds"/> as <c>"1h 05m"</c>, <c>"12m"</c>, or <c>"45s"</c>.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The localized formatted duration.</returns>
    public static string Format(float seconds)
    {
        int total = (int)MathF.Ceiling(MathF.Max(0f, seconds));
        return total >= 3600
            ? GameText.Format("time.hours_minutes", new TextArg("hours", total / 3600), new TextArg("minutes", (total % 3600 / 60).ToString("00", CultureInfo.InvariantCulture)))
            : total >= 60
                ? GameText.Format("time.minutes", new TextArg("minutes", (int)MathF.Ceiling(total / 60f)))
                : GameText.Format("time.seconds", new TextArg("seconds", total));
    }

    /// <summary>Formats <paramref name="seconds"/> with the shared <c>[time]</c> keys into <paramref name="cache"/>.</summary>
    /// <param name="cache">Cached localized text buffer.</param>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The cached localized duration string.</returns>
    public static string Format(CachedText cache, float seconds)
    {
        ArgumentNullException.ThrowIfNull(cache);
        int total = (int)MathF.Ceiling(MathF.Max(0f, seconds));
        return total >= 60
            ? cache.Format("time.minutes", new TextArg("minutes", (int)MathF.Ceiling(total / 60f)))
            : cache.Format("time.seconds", new TextArg("seconds", total));
    }

    /// <summary>Formats <paramref name="seconds"/> compactly (<c>[status_effects] short.*</c>) into <paramref name="cache"/>.</summary>
    /// <param name="cache">Cached localized text buffer.</param>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The cached compact localized duration string.</returns>
    public static string FormatShort(CachedText cache, float seconds)
    {
        ArgumentNullException.ThrowIfNull(cache);
        int total = (int)MathF.Ceiling(MathF.Max(0f, seconds));
        return total >= 60
            ? cache.Format("status_effects.short.minutes", new TextArg("minutes", (int)MathF.Ceiling(total / 60f)))
            : cache.Format("status_effects.short.seconds", new TextArg("seconds", total));
    }

    /// <summary>Formats <paramref name="seconds"/> as a digital countdown (<c>m:ss</c> or <c>h:mm:ss</c>).</summary>
    /// <param name="seconds">Non-negative duration in seconds.</param>
    /// <returns>The formatted clock countdown.</returns>
    public static string FormatClock(int seconds)
    {
        int clamped = Math.Max(0, seconds);
        return clamped >= 3600
            ? string.Create(CultureInfo.InvariantCulture, $"{clamped / 3600}:{clamped / 60 % 60:00}:{clamped % 60:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{clamped / 60}:{clamped % 60:00}");
    }
}
