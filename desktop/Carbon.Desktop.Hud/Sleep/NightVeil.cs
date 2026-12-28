// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Sleep;

/// <summary>The dark of a slept night: a deep sky with a few stars and a crescent moon, warming as the morning comes.</summary>
internal static class NightVeil
{
    private static readonly ColorRgba s_night = new(5, 8, 20, 255);
    private static readonly ColorRgba s_dawn = new(34, 20, 22, 255);
    private static readonly ColorRgba s_moonGlow = new(150, 176, 255, 46);
    private static readonly ColorRgba s_dawnGlow = new(255, 166, 92, 96);
    private static readonly ColorRgba s_moon = new(236, 240, 255, 255);
    private static readonly ColorRgba s_star = new(214, 224, 255, 200);

    // Where the stars stand, in parts of the screen from the moon; fixed, so they do not jump between frames.
    private static readonly Vector2[] s_stars =
    [
        new(-0.31f, -0.02f), new(-0.22f, -0.14f), new(-0.15f, 0.05f), new(-0.08f, -0.11f), new(0.09f, -0.16f),
        new(0.13f, 0.02f), new(0.21f, -0.07f), new(0.29f, -0.15f), new(0.34f, 0.04f), new(-0.38f, -0.12f),
        new(0.41f, -0.05f), new(-0.05f, 0.11f),
    ];

    /// <summary>Gets where the moon stands on a screen.</summary>
    public static Vector2 Moon(int viewportWidth, int viewportHeight) => new(viewportWidth * 0.5f, viewportHeight * 0.36f);

    public static void Draw(GeometryBatch batch, int viewportWidth, int viewportHeight, float darkness, bool morning)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (darkness <= 0f)
        {
            return;
        }

        ColorRgba shade = (morning ? s_dawn : s_night).WithAlphaFactor(darkness);
        batch.FillRectangle(new RectangleF(0f, 0f, viewportWidth, viewportHeight), shade);
        Vector2 moon = Moon(viewportWidth, viewportHeight);
        ColorRgba glow = (morning ? s_dawnGlow : s_moonGlow).WithAlphaFactor(darkness);
        float reach = viewportHeight * (morning ? 0.75f : 0.3f);
        batch.FillRadialGradient(morning ? new Vector2(moon.X, viewportHeight) : moon, reach, glow, glow.WithAlphaFactor(0f), segments: 48);
        if (morning)
        {
            return;
        }

        float seen = darkness * darkness;
        for (int i = 0; i < s_stars.Length; i++)
        {
            Vector2 at = moon + new Vector2(s_stars[i].X * viewportWidth, s_stars[i].Y * viewportHeight);
            batch.FillCircle(at, (i % 3) == 0 ? 1.8f : 1.2f, s_star.WithAlphaFactor(seen), segments: 8);
        }

        // A crescent: the moon, and the sky laid over part of it.
        batch.FillCircle(moon, 22f, s_moon.WithAlphaFactor(seen), segments: 40);
        batch.FillCircle(moon + new Vector2(10f, -6f), 20f, Under(shade, glow), segments: 40);
    }

    // The sky's colour where the glow lies on it, so the hidden part of the moon does not show as a disc.
    private static ColorRgba Under(ColorRgba sky, ColorRgba glow)
    {
        float part = glow.A / 255f;
        return new ColorRgba(
            (byte)(sky.R + ((glow.R - sky.R) * part)),
            (byte)(sky.G + ((glow.G - sky.G) * part)),
            (byte)(sky.B + ((glow.B - sky.B) * part)),
            sky.A);
    }
}
