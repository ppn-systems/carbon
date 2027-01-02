// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.Rendering.Water;

/// <summary>
/// The line where a melt meets a body in it: a shallow curve, lowest in the middle and higher at both ends, which laps
/// slowly. It is straight between its <see cref="Points"/>, as <c>GeometryBatch.CutBelow</c> takes it, so what is painted
/// along it lies on the cut.
/// </summary>
internal static class SurfaceCurve
{
    /// <summary>How many points give the curve.</summary>
    public const int Points = 5;

    // How far the middle lies under the surface height and the ends above the middle, and how far the points lap.
    private const float Dip = 1.5f;
    private const float Rise = 7.5f;
    private const float DipOfWidth = 0.05f;
    private const float RiseOfWidth = 0.2f;
    private const float Lap = 0.6f;
    private const float LapPace = 1.6f;

    /// <summary>Fills <paramref name="into"/> with the curve of a body between <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static void Fill(Span<Vector2> into, float left, float right, float height, float time, uint seed, bool still)
    {
        // A narrow body bends the line less than a wide one.
        float dip = MathF.Min(Dip, (right - left) * DipOfWidth);
        float rise = MathF.Min(Rise, (right - left) * RiseOfWidth);
        for (int i = 0; i < Points; i++)
        {
            float across = i / (Points - 1f);
            float aside = (across * 2f) - 1f;
            float lap = still ? 0f : Lap * MathF.Sin((time * LapPace) + (i * 1.9f) + (seed % 7));
            into[i] = new Vector2(left + ((right - left) * across), height + dip - (rise * aside * aside) + lap);
        }
    }

    /// <summary>Gets the height of <paramref name="curve"/> at <paramref name="x"/>; level beyond its ends.</summary>
    public static float At(ReadOnlySpan<Vector2> curve, float x)
    {
        for (int i = 1; i < curve.Length; i++)
        {
            if (x < curve[i].X)
            {
                float share = Math.Clamp((x - curve[i - 1].X) / (curve[i].X - curve[i - 1].X), 0f, 1f);
                return curve[i - 1].Y + ((curve[i].Y - curve[i - 1].Y) * share);
            }
        }

        return curve[^1].Y;
    }
}
