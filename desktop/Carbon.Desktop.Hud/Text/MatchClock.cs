// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Desktop.Hud.Text;

/// <summary>
/// The countdown text of a duel or a guild war. Every second it can show is written when the first clock is asked for, so
/// a second that passes costs a frame nothing.
/// </summary>
public static class MatchClock
{
    private const int LongestSeconds = 900;

    private static readonly string[] s_clock = Write();

    /// <summary>Gets <paramref name="time"/> as <c>m:ss</c>, rounded up.</summary>
    public static string Format(TimeSpan time) => s_clock[Math.Clamp((int)Math.Ceiling(time.TotalSeconds), 0, LongestSeconds)];

    private static string[] Write()
    {
        string[] clock = new string[LongestSeconds + 1];
        for (int seconds = 0; seconds < clock.Length; seconds++)
        {
            clock[seconds] = string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}");
        }

        return clock;
    }
}
