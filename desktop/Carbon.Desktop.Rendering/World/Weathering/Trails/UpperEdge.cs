// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Weathering.Trails;

/// <summary>
/// The upper edge of a drawing as authored, in design units: the highest opaque point over the middle of each of
/// <see cref="SnowCaps.Columns"/> equal columns. A shape's own turn is not counted.
/// </summary>
internal sealed class UpperEdge
{
    private const int Opaque = 128;
    private const int CapsuleSteps = 8;

    private readonly float[] _tops = new float[SnowCaps.Columns];
    private float _left;

    private UpperEdge()
    {
    }

    /// <summary>Gets the width of one column.</summary>
    public float Width { get; private set; }

    /// <summary>Gets the middle of <paramref name="column"/>.</summary>
    public float Centre(int column) => _left + ((column + 0.5f) * this.Width);

    /// <summary>Gets the top over <paramref name="column"/>, or NaN where nothing is drawn.</summary>
    public float Top(int column) => _tops[column];

    public static UpperEdge Of(CompiledVectorShape[] shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        for (int i = 0; i < shapes.Length; i++)
        {
            if (shapes[i].Color.A >= Opaque)
            {
                shapes[i].Grow(ref min, ref max);
            }
        }

        UpperEdge edge = new() { _left = min.X, Width = min.X <= max.X ? (max.X - min.X) / SnowCaps.Columns : 0f };
        for (int column = 0; column < SnowCaps.Columns; column++)
        {
            float x = edge.Centre(column);
            float top = float.MaxValue;
            for (int i = 0; i < shapes.Length; i++)
            {
                if (shapes[i].Color.A >= Opaque)
                {
                    top = MathF.Min(top, TopAt(in shapes[i], x));
                }
            }

            edge._tops[column] = top < float.MaxValue && edge.Width > 0f ? top : float.NaN;
        }

        return edge;
    }

    // The highest point of one shape over x, or MaxValue where it is not over x.
    private static float TopAt(in CompiledVectorShape shape, float x)
    {
        switch (shape.Kind)
        {
            case VectorShapeKind.Ellipse:
            case VectorShapeKind.Ring:
                float across = shape.P1.X > 0f ? (x - shape.P0.X) / shape.P1.X : 2f;
                return MathF.Abs(across) <= 1f ? shape.P0.Y - (shape.P1.Y * MathF.Sqrt(1f - (across * across))) : float.MaxValue;

            case VectorShapeKind.Rect:
                return x >= shape.P0.X && x <= shape.P0.X + shape.P1.X ? shape.P0.Y : float.MaxValue;

            case VectorShapeKind.Capsule:
            case VectorShapeKind.Line:
                return CapsuleTop(in shape, x);

            case VectorShapeKind.Polygon:
                return PolygonTop(shape.PolygonPoints ?? [], x);

            default:
                return float.MaxValue;
        }
    }

    private static float CapsuleTop(in CompiledVectorShape shape, float x)
    {
        float radius = shape.Thickness * 0.5f;
        float top = float.MaxValue;
        for (int step = 0; step <= CapsuleSteps; step++)
        {
            Vector2 at = Vector2.Lerp(shape.P0, shape.P1, step / (float)CapsuleSteps);
            float across = x - at.X;
            if (MathF.Abs(across) <= radius)
            {
                top = MathF.Min(top, at.Y - MathF.Sqrt((radius * radius) - (across * across)));
            }
        }

        return top;
    }

    private static float PolygonTop(Vector2[] points, float x)
    {
        float top = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            if ((a.X - x) * (b.X - x) <= 0f && a.X != b.X)
            {
                top = MathF.Min(top, float.Lerp(a.Y, b.Y, (x - a.X) / (b.X - a.X)));
            }
        }

        return top;
    }
}
