// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Status.Clock;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Common.Worlds;
using Carbon.Graphics.Batching.Common;
using Carbon.Primitives.Math;

namespace Carbon.App.Hud.Minimap;

/// <summary>What the world's hour does to the colour of the minimap.</summary>
internal static class MinimapDaylight
{
    private const float TwilightHours = 2f;
    private const float NightDim = 0.3f;
    private const float NightWashAlpha = 0.22f;

    private static readonly ColorRgba s_nightWash = new(34, 52, 110, 255);

    /// <summary>
    /// Gets the hour whose daylight the radar takes: <paramref name="hour"/> under the sky, and <see langword="null"/> where
    /// the world has no sky or the mood is sunless, so that <see cref="Tint"/> and <see cref="Wash"/> leave the map alone.
    /// </summary>
    internal static float? Hour(float? hour, WorldKind kind, in UnderworldMood mood) =>
        kind == WorldKind.Dungeon || mood.IsSunless ? null : hour;

    /// <summary>
    /// Gets the terrain tint for the world hour: white through the day, a neutral dim at night, blended over the dawn
    /// (<c>5..7</c>) and dusk (<c>17..19</c>) hours. The tint keeps hue (sand stays sand); the night colour comes from
    /// <see cref="Wash"/> laid over the map. Without an authoritative hour the map stays full bright.
    /// </summary>
    internal static ColorRgba Tint(float? hour)
    {
        byte value = (byte)MathF.Round(255f * (1f - (NightDim * NightFactor(hour))));
        return new ColorRgba(value, value, value, 255);
    }

    /// <summary>
    /// Gets the translucent night-blue wash drawn over the map: the map colour moves about a fifth of the way toward
    /// night blue at midnight instead of being multiplied by it, which turned warm sand grey.
    /// </summary>
    internal static ColorRgba Wash(float? hour) =>
        new(s_nightWash.R, s_nightWash.G, s_nightWash.B, (byte)MathF.Round(255f * NightWashAlpha * NightFactor(hour)));

    private static float NightFactor(float? hour)
    {
        if (hour is not float h)
        {
            return 0f;
        }

        h = DeterministicMath.WrapHour(h);
        float daylight = h switch
        {
            >= WorldClock.DayStartHour and <= WorldClock.DuskStartHour => 1f,
            > WorldClock.DuskStartHour and < WorldClock.DuskStartHour + TwilightHours => 1f - ((h - WorldClock.DuskStartHour) / TwilightHours),
            > WorldClock.DayStartHour - TwilightHours and < WorldClock.DayStartHour => (h - (WorldClock.DayStartHour - TwilightHours)) / TwilightHours,
            _ => 0f,
        };
        return 1f - daylight;
    }
}
