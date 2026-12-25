// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;

namespace Carbon.Desktop.Hud.PlayerFrame;

/// <summary>Power as the player frame writes it: whole below a thousand, else one truncated decimal and K, M, B or T.</summary>
internal static class PowerNumber
{
    private static readonly string[] s_suffixes = ["K", "M", "B", "T"];

    /// <summary>Formats <paramref name="value"/>, never rounding up past what the player has.</summary>
    public static string Format(ulong value)
    {
        if (value < 1000UL)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        ulong unit = 1000UL;
        int step = 0;
        while (step < s_suffixes.Length - 1 && value / unit >= 1000UL)
        {
            unit *= 1000UL;
            step++;
        }

        ulong tenths = value / (unit / 10UL);
        return tenths % 10UL == 0UL
            ? string.Create(CultureInfo.InvariantCulture, $"{tenths / 10UL}{s_suffixes[step]}")
            : string.Create(CultureInfo.InvariantCulture, $"{tenths / 10UL}.{tenths % 10UL}{s_suffixes[step]}");
    }
}
