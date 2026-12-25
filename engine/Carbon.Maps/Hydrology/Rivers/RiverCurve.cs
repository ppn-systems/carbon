// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>A stretch of river as a polyline, and what a stamp asks of it.</summary>
internal readonly ref struct RiverCurve
{
    private readonly ReadOnlySpan<float> _x;
    private readonly ReadOnlySpan<float> _y;

    public RiverCurve(ReadOnlySpan<float> x, ReadOnlySpan<float> y)
    {
        _x = x;
        _y = y;
    }

    /// <summary>Gets the tiles of the region within <paramref name="reach"/> of the curve's bounding box.</summary>
    public TileBox ClipTo(in WaterField field, float reach)
    {
        float loX = float.MaxValue;
        float hiX = float.MinValue;
        float loY = float.MaxValue;
        float hiY = float.MinValue;
        for (int i = 0; i < _x.Length; i++)
        {
            loX = MathF.Min(loX, _x[i]);
            hiX = MathF.Max(hiX, _x[i]);
            loY = MathF.Min(loY, _y[i]);
            hiY = MathF.Max(hiY, _y[i]);
        }

        return field.Clip(loX, hiX, loY, hiY, reach);
    }

    /// <summary>
    /// Gets the radius round the points whose discs cover everything within <paramref name="reach"/> of the curve: the reach,
    /// widened by the longest piece so the discs cover the pieces between the points.
    /// </summary>
    public float CoverRadius(float reach)
    {
        float longest = 0f;
        for (int i = 0; i < _x.Length - 1; i++)
        {
            float dx = _x[i + 1] - _x[i];
            float dy = _y[i + 1] - _y[i];
            longest = MathF.Max(longest, (dx * dx) + (dy * dy));
        }

        return reach + (0.5f * MathF.Sqrt(longest)) + 1f;
    }

    /// <summary>Gets the span of the row at height <paramref name="py"/> that the discs round the points cover.</summary>
    public (float Lo, float Hi) RowSpan(float py, float coverSq)
    {
        float spanLo = float.MaxValue;
        float spanHi = float.MinValue;
        for (int i = 0; i < _x.Length; i++)
        {
            float oy = py - _y[i];
            float sq = coverSq - (oy * oy);
            if (sq > 0f)
            {
                float half = MathF.Sqrt(sq);
                spanLo = MathF.Min(spanLo, _x[i] - half);
                spanHi = MathF.Max(spanHi, _x[i] + half);
            }
        }

        return (spanLo, spanHi);
    }

    /// <summary>Gets the squared distance to the nearest point of the curve and how far along it that lies (0..1).</summary>
    public float NearestSquared(float px, float py, out float along)
    {
        int pieces = _x.Length - 1;
        float bestSq = float.MaxValue;
        along = 0f;
        for (int i = 0; i < pieces; i++)
        {
            float ax = _x[i];
            float ay = _y[i];
            float dx = _x[i + 1] - ax;
            float dy = _y[i + 1] - ay;
            float t = Math.Clamp((((px - ax) * dx) + ((py - ay) * dy)) / MathF.Max((dx * dx) + (dy * dy), 1e-6f), 0f, 1f);
            float ex = px - (ax + (t * dx));
            float ey = py - (ay + (t * dy));
            float sq = (ex * ex) + (ey * ey);
            if (sq < bestSq)
            {
                bestSq = sq;
                along = (i + t) / pieces;
            }
        }

        return bestSq;
    }
}
