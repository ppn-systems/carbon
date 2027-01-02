// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.VectorArt.Rendering.Props;

/// <summary>
/// The edge round the head and the sides of a drawing's solid shapes, as few thin rectangles: the drawing is traced once on a
/// grid of art pixels and the cells just outside it are joined into runs. Glows and shades have no edge. Made once for each
/// drawing and kept; owned by one painter, not thread-safe.
/// </summary>
internal sealed class PropRimShapes
{
    // One art pixel, in the units a drawing is authored in.
    private const float Cell = 1.5f;

    // A shape less opaque than this is a glow or a shade, not a body.
    private const byte SolidFrom = 200;

    private readonly Dictionary<CompiledVectorShape[], CompiledVectorShape[]> _made = new();

    /// <summary>Gets the edge of the body of <paramref name="shapes"/>, which begins at <paramref name="first"/>.</summary>
    public CompiledVectorShape[] Of(CompiledVectorShape[] shapes, int first)
    {
        if (!_made.TryGetValue(shapes, out CompiledVectorShape[]? edge))
        {
            edge = Trace(shapes.AsSpan(first));
            _made.Add(shapes, edge);
        }

        return edge;
    }

    private static CompiledVectorShape[] Trace(ReadOnlySpan<CompiledVectorShape> shapes)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (ref readonly CompiledVectorShape shape in shapes)
        {
            if (shape.Color.A >= SolidFrom)
            {
                shape.Grow(ref min, ref max);
            }
        }

        if (max.X <= min.X)
        {
            return [];
        }

        // Two cells of room all round, so that every cell of the edge has its neighbours in the grid.
        min -= new Vector2(2f * Cell);
        int width = (int)MathF.Ceiling((max.X - min.X) / Cell) + 3;
        int height = (int)MathF.Ceiling((max.Y - min.Y) / Cell) + 3;
        bool[] body = new bool[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Vector2 at = min + (new Vector2(x + 0.5f, y + 0.5f) * Cell);
                foreach (ref readonly CompiledVectorShape shape in shapes)
                {
                    if (shape.Color.A >= SolidFrom && Holds(in shape, at))
                    {
                        body[(y * width) + x] = true;
                        break;
                    }
                }
            }
        }

        // Runs of edge cells in a row; a run that repeats the one above it makes that rectangle taller.
        List<(int X, int Y, int Wide, int High)> runs = new();
        // The two lowest rows of the body stand in its shadow and get none.
        for (int y = 1; y < height - 4; y++)
        {
            int from = -1;
            for (int x = 1; x < width; x++)
            {
                int i = (y * width) + x;
                bool edge = x < width - 1 && !body[i] && (body[i + width] || body[i - 1] || body[i + 1]);
                if (edge && from < 0)
                {
                    from = x;
                }
                else if (!edge && from >= 0)
                {
                    Join(runs, from, y, x - from);
                    from = -1;
                }
            }
        }

        CompiledVectorShape[] made = new CompiledVectorShape[runs.Count];
        for (int i = 0; i < made.Length; i++)
        {
            (int x, int y, int wide, int high) = runs[i];
            made[i] = new CompiledVectorShape(
                VectorShapeKind.Rect, VectorBoneId.Root, VectorFacingFilter.Any, min + (new Vector2(x, y) * Cell),
                new Vector2(wide, high) * Cell, 0f, 0f, new ColorRgba(255, 255, 255, 255), false, default, 0f, null);
        }

        return made;
    }

    private static void Join(List<(int X, int Y, int Wide, int High)> runs, int x, int y, int wide)
    {
        for (int i = runs.Count - 1; i >= 0; i--)
        {
            (int left, int top, int across, int high) = runs[i];
            if (left == x && across == wide && top + high == y)
            {
                runs[i] = (x, top, wide, high + 1);
                return;
            }
        }

        runs.Add((x, y, wide, 1));
    }

    // Whether a point of the drawing lies in a shape or its outline.
    private static bool Holds(in CompiledVectorShape s, Vector2 at)
    {
        float pad = s.HasOutline ? s.OutlineThickness : 0f;
        if (s.Kind == VectorShapeKind.Rect)
        {
            Vector2 half = s.P1 * 0.5f;
            Vector2 local = Unturn(at - s.P0 - half, s.RotRad);
            return MathF.Abs(local.X) <= half.X + pad && MathF.Abs(local.Y) <= half.Y + pad;
        }

        if (s.Kind is VectorShapeKind.Ellipse or VectorShapeKind.Ring)
        {
            Vector2 local = Unturn(at - s.P0, s.RotRad) / (s.P1 + new Vector2(MathF.Max(pad, 0.01f)));
            return local.LengthSquared() <= 1f;
        }

        if (s.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line)
        {
            Vector2 along = s.P1 - s.P0;
            float share = Math.Clamp(Vector2.Dot(at - s.P0, along) / MathF.Max(along.LengthSquared(), 1e-4f), 0f, 1f);
            return Vector2.Distance(at, s.P0 + (along * share)) <= (s.Thickness * 0.5f) + pad;
        }

        if (s.Kind != VectorShapeKind.Polygon || s.PolygonPoints is not { Length: >= 3 } points)
        {
            return false;
        }

        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[j];
            if ((a.Y > at.Y) != (b.Y > at.Y) && at.X < a.X + ((at.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X)))
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static Vector2 Unturn(Vector2 offset, float radians)
    {
        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);
        return new Vector2((offset.X * cos) + (offset.Y * sin), (offset.Y * cos) - (offset.X * sin));
    }
}
