// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// The light, middle and dark bands of a convex polygon along any axis, with the shares of
/// <see cref="GeometryBatch.FillConvexPolygonBanded"/>, which knows only the vertical of the screen.
/// </summary>
internal static class TurnedBands
{
    private const float LightShare = 0.30f;

    /// <summary>Fills <paramref name="polygon"/> in bands that follow one another along <paramref name="down"/>.</summary>
    public static void Fill(GeometryBatch batch, ReadOnlySpan<Vector2> polygon, Vector2 down, in Colours colours, float darkShare)
    {
        float first = float.MaxValue;
        float last = float.MinValue;
        for (int i = 0; i < polygon.Length; i++)
        {
            float along = Vector2.Dot(polygon[i], down);
            first = MathF.Min(first, along);
            last = MathF.Max(last, along);
        }

        float lightEnd = first + ((last - first) * LightShare);
        float darkStart = last - ((last - first) * darkShare);

        // A slice of a convex polygon has at most two corners more than it.
        Span<Vector2> slice = stackalloc Vector2[polygon.Length + 2];
        Span<Vector2> rest = stackalloc Vector2[polygon.Length + 2];
        Paint(batch, slice[..Clip(polygon, slice, down, lightEnd)], colours.Light);
        Paint(batch, slice[..Clip(polygon, slice, -down, -darkStart)], colours.Dark);
        int below = Clip(polygon, rest, -down, -lightEnd);
        Paint(batch, slice[..Clip(rest[..below], slice, down, darkStart)], colours.Mid);
    }

    private static void Paint(GeometryBatch batch, ReadOnlySpan<Vector2> slice, ColorRgba colour)
    {
        if (slice.Length >= 3)
        {
            batch.FillConvexPolygon(slice, colour);
        }
    }

    // Sutherland-Hodgman against one line: keeps what lies no further than limit along the axis.
    private static int Clip(ReadOnlySpan<Vector2> source, Span<Vector2> target, Vector2 axis, float limit)
    {
        if (source.IsEmpty)
        {
            return 0;
        }

        int count = 0;
        Vector2 a = source[0];
        float alongA = Vector2.Dot(a, axis);
        for (int i = 1; i <= source.Length; i++)
        {
            Vector2 b = i < source.Length ? source[i] : source[0];
            float alongB = Vector2.Dot(b, axis);
            if (alongA <= limit)
            {
                target[count++] = a;
            }

            if ((alongA <= limit) != (alongB <= limit))
            {
                target[count++] = Vector2.Lerp(a, b, (limit - alongA) / (alongB - alongA));
            }

            a = b;
            alongA = alongB;
        }

        return count;
    }

    /// <summary>The colours of the three bands.</summary>
    /// <param name="Light">Toward the head.</param>
    /// <param name="Mid">Between.</param>
    /// <param name="Dark">Toward the feet.</param>
    public readonly record struct Colours(ColorRgba Light, ColorRgba Mid, ColorRgba Dark);
}
