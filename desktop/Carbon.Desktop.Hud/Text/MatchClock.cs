// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Hud.Text;

/// <summary>The countdown text of a duel or a guild war, built once per second shown so the frame does not allocate.</summary>
public static class MatchClock
{
    private static readonly string?[] s_clock = new string?[901];

    /// <summary>Gets <paramref name="time"/> as <c>m:ss</c>, rounded up.</summary>
    public static string Format(TimeSpan time)
    {
        int seconds = Math.Clamp((int)Math.Ceiling(time.TotalSeconds), 0, s_clock.Length - 1);
        return s_clock[seconds] ??= string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
    }
}
