// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>The easings, rings and colour mixes the ways of arriving are built from.</summary>
internal static class ArrivalCurves
{
    /// <summary>Height of a shape on the ground over its width, as the world draws its ground.</summary>
    public const float Flatten = 0.42f;

    private static readonly ColorRgba s_dark = new(18, 22, 40, 255);
    private static readonly ColorRgba s_light = new(255, 244, 214, 255);

    /// <summary>Where <paramref name="value"/> lies between <paramref name="from"/> and <paramref name="to"/>, 0 to 1.</summary>
    public static float Share(float value, float from, float to) => Math.Clamp((value - from) / (to - from), 0f, 1f);

    /// <summary>Fast at first, settling at the end.</summary>
    public static float EaseOut(float k) => 1f - ((1f - k) * (1f - k));

    /// <summary>Starts and ends gently.</summary>
    public static float Smooth(float k) => k * k * (3f - (2f * k));

    /// <summary>Runs a tenth past the end and comes back.</summary>
    public static float Overshoot(float k)
    {
        const float back = 1.70158f;
        float x = k - 1f;
        return 1f + ((back + 1f) * x * x * x) + (back * x * x);
    }

    /// <summary>The point of a flattened ring of radius <paramref name="radius"/> at <paramref name="angle"/>.</summary>
    public static Vector2 Ring(float angle, float radius) => new(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * Flatten);

    /// <summary>The colour <paramref name="share"/> of the way from one to another, keeping the first one's alpha.</summary>
    public static ColorRgba Mix(ColorRgba from, ColorRgba to, float share) => new(
        (byte)(from.R + ((to.R - from.R) * share)),
        (byte)(from.G + ((to.G - from.G) * share)),
        (byte)(from.B + ((to.B - from.B) * share)),
        from.A);

    /// <summary>A colour toward the blue-violet of shade.</summary>
    public static ColorRgba Darken(ColorRgba colour, float share) => Mix(colour, s_dark, share);

    /// <summary>A colour toward warm light.</summary>
    public static ColorRgba Lighten(ColorRgba colour, float share) => Mix(colour, s_light, share);

    /// <summary>A flat round patch on the ground, made of rows.</summary>
    public static void Pool(float radius, ColorRgba colour, float alpha, ref ArrivalCells cells)
    {
        const int rows = 5;
        float row = MathF.Max(1.8f, radius * Flatten * 2f / rows);
        for (int i = 0; i < rows && radius > 0f && alpha > 0f; i++)
        {
            float y = (i - (rows / 2)) / (rows * 0.5f);
            float half = radius * MathF.Sqrt(1f - (y * y));
            cells.Add(new Vector2(0f, (i - (rows / 2)) * row), half * 2f, row, colour, alpha, ArrivalLayer.Ground);
        }
    }

    /// <summary>
    /// One large flat patch whose rim breaks up in a checker: each row of it ends in squares of half its height, set out
    /// by turns above and below. It is opaque, so that its rows leave no seam: it comes and goes by its size.
    /// </summary>
    public static void DitheredPool(float radius, ColorRgba colour, ref ArrivalCells cells)
    {
        const int rows = 9;
        float row = radius * Flatten * 2f / rows;
        float dot = row * 0.5f;
        for (int i = 0; i < rows && radius > 1f; i++)
        {
            float y = (i - (rows / 2)) / (rows * 0.5f);
            float half = MathF.Max(dot, (radius * MathF.Sqrt(1f - (y * y))) - row);
            float centre = (i - (rows / 2)) * row;
            cells.Add(new Vector2(0f, centre), half * 2f, row * 1.3f, colour, 1f, ArrivalLayer.Ground);
            for (int side = -1; side <= 1; side += 2)
            {
                cells.Add(new Vector2(side * (half + (dot * 0.5f)), centre - (dot * 0.5f)), dot, colour, 1f, ArrivalLayer.Ground);
                cells.Add(new Vector2(side * (half + (dot * 1.5f)), centre + (dot * 0.5f)), dot, colour, 1f, ArrivalLayer.Ground);
            }
        }
    }
}
