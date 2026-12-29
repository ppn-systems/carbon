// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>A smooth line through points given from left to right, asked for its row at a column.</summary>
internal readonly struct SeaCurve(params Vector2[] points)
{
    public float Left => points[0].X;

    public float Right => points[^1].X;

    public float At(float x)
    {
        int i = 0;
        while (i < points.Length - 2 && x > points[i + 1].X)
        {
            i++;
        }

        Vector2 a = points[i];
        Vector2 b = points[i + 1];
        float t = Math.Clamp((x - a.X) / (b.X - a.X), 0f, 1f);

        // Cubic through the two points with the slope of their neighbours.
        float before = i > 0 ? (b.Y - points[i - 1].Y) / (b.X - points[i - 1].X) : (b.Y - a.Y) / (b.X - a.X);
        float after = i + 2 < points.Length ? (points[i + 2].Y - a.Y) / (points[i + 2].X - a.X) : (b.Y - a.Y) / (b.X - a.X);
        float run = b.X - a.X;
        float t2 = t * t;
        float t3 = t2 * t;
        return (((2f * t3) - (3f * t2) + 1f) * a.Y) + ((t3 - (2f * t2) + t) * run * before) +
            (((-2f * t3) + (3f * t2)) * b.Y) + ((t3 - t2) * run * after);
    }
}
