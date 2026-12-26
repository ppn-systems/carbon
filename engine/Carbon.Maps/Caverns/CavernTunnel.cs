// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Caverns;

/// <summary>One curved tunnel of a pocket, walked as points along its curve.</summary>
internal readonly struct CavernTunnel
{
    private const int Samples = 14;

    private readonly Vector2[] _points;

    public CavernTunnel(Vector2 start, Vector2 control, Vector2 end, float halfWidth)
    {
        this.HalfWidth = halfWidth;
        _points = new Vector2[Samples + 1];
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minY = float.MaxValue;
        float maxY = float.MinValue;
        for (int i = 0; i <= Samples; i++)
        {
            float u = i / (float)Samples;
            float inv = 1f - u;
            float w0 = inv * inv;
            float w1 = 2f * inv * u;
            float w2 = u * u;
            Vector2 q = (w0 * start) + (w1 * control) + (w2 * end);
            _points[i] = q;
            minX = MathF.Min(minX, q.X);
            maxX = MathF.Max(maxX, q.X);
            minY = MathF.Min(minY, q.Y);
            maxY = MathF.Max(maxY, q.Y);
        }

        float pad = halfWidth + 0.76f;
        this.Bounds = new CavernBounds(minX - pad, maxX + pad, minY - pad, maxY + pad);
    }

    public float HalfWidth { get; }

    public CavernBounds Bounds { get; }

    /// <summary>Whether the tunnel opens a tile inside its <see cref="Bounds"/>, given the wall noise there (-1 to 1).</summary>
    public bool Opens(float x, float y, float noise)
    {
        Vector2 p = new(x, y);
        float minSq = float.MaxValue;
        for (int i = 0; i < _points.Length; i++)
        {
            float dSq = Vector2.DistanceSquared(p, _points[i]);
            if (dSq < minSq)
            {
                minSq = dSq;
            }
        }

        float effectiveRadius = this.HalfWidth + (noise * 0.75f);
        return minSq <= effectiveRadius * effectiveRadius;
    }
}
