// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Carbon.ArtStudio.Authoring;

/// <summary>Evaluates Catmull-Rom splines, tangents, normals, and inward polygon offsets for <see cref="SketchPrimitives"/>.</summary>
internal static class SplineMath
{
    public static Vector2 EvaluateCatmullRom(IReadOnlyList<Vector2> pts, float t)
    {
        if (pts.Count == 0)
        {
            return Vector2.Zero;
        }

        if (pts.Count == 1)
        {
            return pts[0];
        }

        if (pts.Count == 2)
        {
            return Vector2.Lerp(pts[0], pts[1], Math.Clamp(t, 0f, 1f));
        }

        int spanCount = pts.Count - 1;
        float scaled = Math.Clamp(t, 0f, 1f) * spanCount;
        int seg = Math.Min(spanCount - 1, (int)MathF.Floor(scaled));
        float u = scaled - seg;

        Vector2 p0 = seg > 0 ? pts[seg - 1] : pts[0] + (pts[0] - pts[1]);
        Vector2 p1 = pts[seg];
        Vector2 p2 = pts[seg + 1];
        Vector2 p3 = seg + 2 < pts.Count ? pts[seg + 2] : pts[^1] + (pts[^1] - pts[^2]);

        float u2 = u * u;
        float u3 = u2 * u;

        return 0.5f * ((2f * p1)
            + ((-p0 + p2) * u)
            + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * u2)
            + ((-p0 + (3f * p1) - (3f * p2) + p3) * u3));
    }

    public static float EvaluateScalar(IReadOnlyList<float> values, float t)
    {
        if (values.Count == 0)
        {
            return 1f;
        }

        if (values.Count == 1)
        {
            return values[0];
        }

        float scaled = Math.Clamp(t, 0f, 1f) * (values.Count - 1);
        int i = Math.Min(values.Count - 2, (int)MathF.Floor(scaled));
        float u = scaled - i;
        return values[i] + ((values[i + 1] - values[i]) * u);
    }

    public static List<Vector2> SampleCurve(IReadOnlyList<Vector2> anchors, int segments)
    {
        int count = Math.Max(2, segments);
        List<Vector2> result = new(count + 1);
        for (int i = 0; i <= count; i++)
        {
            result.Add(EvaluateCatmullRom(anchors, (float)i / count));
        }

        return result;
    }

    public static List<Vector2> ComputeNormals(IReadOnlyList<Vector2> pts)
    {
        List<Vector2> normals = new(pts.Count);
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 tangent;
            if (i == 0)
            {
                tangent = pts[1] - pts[0];
            }
            else if (i == pts.Count - 1)
            {
                tangent = pts[^1] - pts[^2];
            }
            else
            {
                tangent = pts[i + 1] - pts[i - 1];
            }

            if (tangent.LengthSquared() < 1e-6f)
            {
                tangent = Vector2.UnitX;
            }
            else
            {
                tangent = Vector2.Normalize(tangent);
            }

            normals.Add(new Vector2(-tangent.Y, tangent.X));
        }

        return normals;
    }

    public static List<Vector2> InsetPolygon(IReadOnlyList<Vector2> polygon, float inset)
    {
        int n = polygon.Count;
        if (n < 3)
        {
            return [.. polygon];
        }

        float area = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % n];
            area += (a.X * b.Y) - (b.X * a.Y);
        }

        float sign = area >= 0f ? 1f : -1f;
        List<Vector2> result = new(n);

        for (int i = 0; i < n; i++)
        {
            Vector2 prev = polygon[(i - 1 + n) % n];
            Vector2 curr = polygon[i];
            Vector2 next = polygon[(i + 1) % n];

            Vector2 e1 = SafeNormalize(curr - prev);
            Vector2 e2 = SafeNormalize(next - curr);

            Vector2 n1 = new Vector2(-e1.Y, e1.X) * sign;
            Vector2 n2 = new Vector2(-e2.Y, e2.X) * sign;
            Vector2 bisector = n1 + n2;
            float lenSq = bisector.LengthSquared();
            if (lenSq < 1e-5f)
            {
                result.Add(curr + (n1 * inset));
                continue;
            }

            Vector2 dir = bisector / MathF.Sqrt(lenSq);
            float denom = MathF.Max(0.45f, Vector2.Dot(dir, n1));
            float dist = Math.Min(inset * 1.6f, inset / denom);
            result.Add(curr + (dir * dist));
        }

        return result;
    }

    private static Vector2 SafeNormalize(Vector2 v)
    {
        float len = v.Length();
        return len < 1e-5f ? Vector2.UnitX : v / len;
    }
}
