// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Abstractions.Localization.Text;

/// <summary>
/// The one owner of written time (ADR-141 D5): words for a length of time, a clock for a running countdown, the short
/// labels under icons, and a day as the language writes it.
/// </summary>
public static class DurationTextFormatter
{
    /// <summary>
    /// Writes a length of time as words in up to two units (<c>1h 5m</c>, <c>1m 30s</c>, <c>45s</c>), never rounded to a
    /// longer unit than it is. A second that has begun counts as whole.
    /// </summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The localized formatted duration.</returns>
    public static string Format(float seconds)
    {
        Span<TextArg> args = [default, default];
        string key = Words(seconds, args, out int count);
        return GameText.Format(key, args[..count]);
    }

    /// <summary>Formats like <see cref="Format(float)"/> into <paramref name="cache"/>.</summary>
    /// <param name="cache">Cached localized text buffer.</param>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The cached localized duration string.</returns>
    public static string Format(CachedText cache, float seconds)
    {
        ArgumentNullException.ThrowIfNull(cache);
        Span<TextArg> args = [default, default];
        string key = Words(seconds, args, out int count);
        return cache.Format(key, args[..count]);
    }

    // The keys are literals, so the unused-key guard sees every one.
    private static string Words(float seconds, Span<TextArg> args, out int count)
    {
        int total = (int)MathF.Ceiling(MathF.Max(0f, seconds));
        int hours = total / 3600;
        int minutes = total % 3600 / 60;
        int rest = total % 60;
        if (hours > 0)
        {
            args[0] = new TextArg("hours", hours);
            args[1] = new TextArg("minutes", minutes);
            count = minutes > 0 ? 2 : 1;
            return minutes > 0 ? "time.hours_minutes" : "time.hours";
        }

        if (minutes > 0)
        {
            args[0] = new TextArg("minutes", minutes);
            args[1] = new TextArg("seconds", rest);
            count = rest > 0 ? 2 : 1;
            return rest > 0 ? "time.minutes_seconds" : "time.minutes";
        }

        args[0] = new TextArg("seconds", rest);
        count = 1;
        return "time.seconds";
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
        Span<char> buffer = stackalloc char[ClockLength];
        return new string(buffer[..FormatClock(seconds, buffer)]);
    }

    /// <summary>Writes the day of <paramref name="moment"/>, in its own offset, as the language writes a day.</summary>
    public static string Day(DateTimeOffset moment) => moment.ToString(GameText.Current.Locale.DateFormat, CultureInfo.InvariantCulture);

    /// <summary>Writes <see cref="Day"/> followed by the hour and minute.</summary>
    public static string DayAndTime(DateTimeOffset moment) => string.Create(CultureInfo.InvariantCulture, $"{Day(moment)} {moment:HH:mm}");

    /// <summary>The seconds of a clock a template places itself (<c>2:05</c>): two digits.</summary>
    public static string ClockPart(int seconds) => seconds.ToString("00", CultureInfo.InvariantCulture);

    /// <summary>The longest clock countdown <see cref="FormatClock(int, Span{char})"/> writes.</summary>
    public const int ClockLength = 12;

    /// <summary>Writes the countdown of <see cref="FormatClock(int)"/> into <paramref name="destination"/> without allocating.</summary>
    /// <param name="seconds">Duration in seconds; a negative one counts as 0.</param>
    /// <param name="destination">At least <see cref="ClockLength"/> long.</param>
    /// <returns>The number of characters written.</returns>
    public static int FormatClock(int seconds, Span<char> destination)
    {
        int clamped = Math.Max(0, seconds);
        int length;
        if (clamped >= 3600)
        {
            _ = destination.TryWrite(CultureInfo.InvariantCulture, $"{clamped / 3600}:{clamped / 60 % 60:00}:{clamped % 60:00}", out length);
        }
        else
        {
            _ = destination.TryWrite(CultureInfo.InvariantCulture, $"{clamped / 60}:{clamped % 60:00}", out length);
        }

        return length;
    }
}
