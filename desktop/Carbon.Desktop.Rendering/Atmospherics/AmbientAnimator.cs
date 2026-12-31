// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// What the animated layers over the terrain share: the sky colour open water reflects and the seeded values they draw from.
/// </summary>
internal static class AmbientAnimator
{
    private static readonly ColorRgba[] s_skyKeys =
    [
        new(96, 122, 190, 255),  // midnight
        new(110, 130, 196, 255), // before dawn
        new(255, 196, 160, 255), // dawn
        new(214, 236, 255, 255), // morning
        new(214, 236, 255, 255), // afternoon
        new(255, 200, 140, 255), // sunset
        new(110, 120, 196, 255), // dusk
        new(96, 122, 190, 255),  // midnight
    ];

    /// <summary>
    /// Gets the colour open water reflects at an hour: pale sky blue by day, warm gold around sunset and dawn, cool
    /// moonlit blue at night.
    /// </summary>
    /// <param name="hour">Hour of day, wrapped to 0..24.</param>
    /// <param name="bloodMoon">Blood Moon active strength, 0..1.</param>
    /// <returns>The reflected sky colour (opaque).</returns>
    public static ColorRgba SkyTint(float hour, float bloodMoon = 0f)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        ReadOnlySpan<float> hours = [0f, 5f, 6.5f, 9f, 16.5f, 18.5f, 20.5f, 24f];
        ColorRgba baseSky = s_skyKeys[^1];
        for (int i = 0; i + 1 < hours.Length; i++)
        {
            if (h <= hours[i + 1])
            {
                float t = (h - hours[i]) / (hours[i + 1] - hours[i]);
                ColorRgba a = s_skyKeys[i];
                ColorRgba c = s_skyKeys[i + 1];
                baseSky = ColorRgba.MixOpaque(a, c, t);
                break;
            }
        }

        if (bloodMoon <= 0.001f)
        {
            return baseSky;
        }

        return ColorRgba.MixOpaque(baseSky, new ColorRgba(148, 42, 48), bloodMoon);
    }

    /// <summary>Fractional part.</summary>
    public static float Frac(float v) => v - MathF.Floor(v);

    /// <summary>Stable pseudo-random value in [0, 1] for a seed and an index.</summary>
    public static float Hash01(uint seed, int i) => VectorArtHash.Hash01(seed, i);
}
