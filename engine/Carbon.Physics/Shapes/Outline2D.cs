// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Physics.Shapes;

/// <summary>Questions about the outline of a polygon, given as its corners in order. Zero allocation.</summary>
public static class Outline2D
{
    /// <summary>
    /// Gets the point of the outline nearest to <paramref name="point"/>; of two edges as near, the one that comes first.
    /// </summary>
    /// <param name="point">The point asked from.</param>
    /// <param name="corners">The corners in order; the last one joins the first. At least one.</param>
    public static Vector2 Nearest(Vector2 point, ReadOnlySpan<Vector2> corners)
    {
        Vector2 nearest = NearestOnSegment(point, corners[0], corners[1 % corners.Length]);
        float best = (point - nearest).LengthSquared();
        for (int i = 1; i < corners.Length; i++)
        {
            Vector2 candidate = NearestOnSegment(point, corners[i], corners[(i + 1) % corners.Length]);
            float distSq = (point - candidate).LengthSquared();
            if (distSq < best)
            {
                best = distSq;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private static Vector2 NearestOnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 1e-6f)
        {
            return a;
        }

        float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
        return a + (ab * t);
    }
}
