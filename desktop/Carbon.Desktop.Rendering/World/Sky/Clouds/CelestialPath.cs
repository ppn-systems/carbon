// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>
/// Where sun and moon stand at an hour: they rise on the left, stand highest at noon or midnight and set on the right, low and
/// warm near the horizon. A pure function of the clock.
/// </summary>
internal static class CelestialPath
{
    // Hours of the day the sun is up, a little past the two twilights the palette is warm in.
    private const float Sunrise = 5.2f;
    private const float Sunset = 19.6f;

    // The moon takes the other half of the clock.
    private const float Moonrise = 18f;
    private const float MoonHours = 12f;

    // Shares of the window the arc spans: across, and down from the top.
    private const float Left = 0.10f;
    private const float Right = 0.90f;
    private const float Zenith = 0.13f;
    private const float Horizon = 0.56f;

    /// <summary>Returns the sun's place as shares of the window.</summary>
    public static Vector2 Sun(float hour) => Arc((Wrap(hour) - Sunrise) / (Sunset - Sunrise));

    /// <summary>Returns the moon's place as shares of the window.</summary>
    public static Vector2 Moon(float hour) => Arc((Wrap(hour) - Moonrise + 24f) % 24f / MoonHours);

    /// <summary>Returns how near the horizon a place stands, 0 high to 1 low; it is what warms a light.</summary>
    public static float Lowness(Vector2 place) => Math.Clamp((place.Y - 0.24f) / (Horizon - 0.24f), 0f, 1f);

    private static float Wrap(float hour) => ((hour % 24f) + 24f) % 24f;

    private static Vector2 Arc(float way)
    {
        float t = Math.Clamp(way, 0f, 1f);
        float up = MathF.Sin(MathF.PI * t);
        return new Vector2(Left + ((Right - Left) * t), Horizon - ((Horizon - Zenith) * up));
    }
}
