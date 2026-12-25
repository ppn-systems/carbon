// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Batching.Geometry;

/// <summary>
/// The corners of a circle of radius 1, for any number of corners: each number is computed the first time it is asked
/// for and kept.
/// </summary>
internal sealed class UnitCircle
{
    private Vector2[]?[] _circles = new Vector2[]?[128];

    /// <summary>The <paramref name="corners"/> points, clockwise on screen from (1, 0).</summary>
    public ReadOnlySpan<Vector2> Of(int corners)
    {
        if (corners >= _circles.Length)
        {
            Array.Resize(ref _circles, corners + 1);
        }

        return _circles[corners] ??= Compute(corners);
    }

    private static Vector2[] Compute(int corners)
    {
        Vector2[] points = new Vector2[corners];
        float step = MathF.PI * 2.0f / corners;
        for (int i = 0; i < corners; i++)
        {
            float angle = i * step;
            points[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        return points;
    }
}
