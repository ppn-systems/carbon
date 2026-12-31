// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>
/// Turns an item's vector art into cells, at its forge level's colours. A long thing is laid flat: its long side level,
/// its tip to the left where the hammer does not come from, and the side the light fell on still on top.
/// </summary>
internal static class ItemRasterizer
{
    /// <summary>Cells for one design unit of item art (the art spans 20).</summary>
    private const float Scale = 1.4f;

    /// <summary>Half a cell in design units: no stroke is thinner than a cell.</summary>
    private const float Thinnest = 0.5f / Scale;

    /// <summary>A picture this much longer than it is broad is laid flat.</summary>
    private const float Elongated = 3f;

    public static void Rasterize(ItemCells cells, CompiledItemVectorArt item, byte level)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(item);
        Paint(cells, item, level, turn: 0f, mirrored: false);
        if (TryGetLongAxis(cells, out float angle))
        {
            Vector2 lie = Turn(item.TipPoint - item.GripPoint, -angle);
            Paint(cells, item, level, -angle, mirrored: lie.X > 0f);
        }

        cells.Seal();
    }

    private static Vector2 Turn(Vector2 v, float radians)
    {
        (float sin, float cos) = MathF.SinCos(radians);
        return new Vector2((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos));
    }

    private static bool TryGetLongAxis(ItemCells cells, out float angle)
    {
        Vector2 sum = Vector2.Zero;
        int count = 0;
        for (int row = 0; row < ItemCells.Size; row++)
        {
            for (int column = 0; column < ItemCells.Size; column++)
            {
                if (cells.KindAt(column, row) != CellKind.Empty)
                {
                    sum += new Vector2(column, row);
                    count++;
                }
            }
        }

        angle = 0f;
        if (count == 0)
        {
            return false;
        }

        Vector2 mean = sum / count;
        float xx = 0f;
        float yy = 0f;
        float xy = 0f;
        for (int row = 0; row < ItemCells.Size; row++)
        {
            for (int column = 0; column < ItemCells.Size; column++)
            {
                if (cells.KindAt(column, row) != CellKind.Empty)
                {
                    Vector2 d = new Vector2(column, row) - mean;
                    xx += d.X * d.X;
                    yy += d.Y * d.Y;
                    xy += d.X * d.Y;
                }
            }
        }

        float spread = MathF.Sqrt(((xx - yy) * (xx - yy)) + (4f * xy * xy));
        float major = (xx + yy + spread) * 0.5f;
        float minor = MathF.Max(1f, (xx + yy - spread) * 0.5f);
        angle = 0.5f * MathF.Atan2(2f * xy, xx - yy);
        return major / minor >= Elongated;
    }

    // The painter's order of the art: each shape's outline, then its fill, later shapes on top.
    private static void Paint(ItemCells cells, CompiledItemVectorArt item, byte level, float turn, bool mirrored)
    {
        cells.Clear();
        ItemArtTint tint = level == 0 ? ItemArtTint.None : EnhancementTierStyles.Get(level).Tint;
        CompiledVectorShape[] shapes = item.Shapes;
        for (int s = 0; s < shapes.Length; s++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[s];
            ColorRgba fill = tint.IsNone ? shape.Color : tint.ApplyFill(shape.Color);
            ColorRgba outline = tint.IsNone ? shape.OutlineColor : tint.ApplyOutline(shape.OutlineColor);
            (ColorRgba light, ColorRgba dark) = shape.Shade <= 0f ? (fill, fill)
                : fill == shape.Color ? (shape.LightBand, shape.DarkBand)
                : ShadeRamp.For(fill, shape.Shade);
            (int top, int bottom) = Rows(in shape, turn, mirrored);
            for (int row = 0; row < ItemCells.Size; row++)
            {
                for (int column = 0; column < ItemCells.Size; column++)
                {
                    Vector2 p = ToDesign(column, row, turn, mirrored);
                    CellKind kind = Cover(in shape, p);
                    if (kind == CellKind.Outline)
                    {
                        cells.Set(column, row, kind, outline);
                    }
                    else if (kind == CellKind.Body && fill.A > 96)
                    {
                        float down = bottom > top ? (float)(row - top) / (bottom - top) : 0.5f;
                        cells.Set(column, row, kind, down < 0.3f ? light : down > 0.75f ? dark : fill);
                    }
                }
            }
        }
    }

    private static Vector2 ToDesign(int column, int row, float turn, bool mirrored)
    {
        Vector2 at = new(column + 0.5f - (ItemCells.Size * 0.5f), row + 0.5f - (ItemCells.Size * 0.5f));
        at.X = mirrored ? -at.X : at.X;
        return Turn(at / Scale, -turn);
    }

    // The rows a shape reaches once turned, for its light and dark bands.
    private static (int Top, int Bottom) Rows(in CompiledVectorShape shape, float turn, bool mirrored)
    {
        int top = ItemCells.Size;
        int bottom = 0;
        for (int row = 0; row < ItemCells.Size; row++)
        {
            for (int column = 0; column < ItemCells.Size; column++)
            {
                if (Cover(in shape, ToDesign(column, row, turn, mirrored)) != CellKind.Empty)
                {
                    top = Math.Min(top, row);
                    bottom = Math.Max(bottom, row);
                }
            }
        }

        return (top, bottom);
    }

    private static CellKind Cover(in CompiledVectorShape s, Vector2 p)
    {
        float edge = s.HasOutline ? s.OutlineThickness : 0f;
        switch (s.Kind)
        {
            case VectorShapeKind.Ellipse:
                {
                    Vector2 q = Turn(p - s.P0, -s.RotRad);
                    return Oval(q, s.P1.X, s.P1.Y) <= 1f ? CellKind.Body
                        : edge > 0f && Oval(q, s.P1.X + edge, s.P1.Y + edge) <= 1f ? CellKind.Outline
                        : CellKind.Empty;
                }

            case VectorShapeKind.Rect:
                {
                    Vector2 q = Turn(p - (s.P0 + (s.P1 * 0.5f)), -s.RotRad);
                    float dx = MathF.Abs(q.X) - (s.P1.X * 0.5f);
                    float dy = MathF.Abs(q.Y) - (s.P1.Y * 0.5f);
                    float out_ = MathF.Max(dx, dy);
                    return out_ <= 0f ? CellKind.Body : out_ <= edge ? CellKind.Outline : CellKind.Empty;
                }

            case VectorShapeKind.Capsule:
                {
                    float d = Distance(p, s.P0, s.P1);
                    float half = MathF.Max(Thinnest, s.Thickness * 0.5f);
                    return d <= half ? CellKind.Body : edge > 0f && d <= half + (edge * 0.7f) ? CellKind.Outline : CellKind.Empty;
                }

            case VectorShapeKind.Line:
                return Distance(p, s.P0, s.P1) <= MathF.Max(Thinnest, s.Thickness * 0.5f) ? CellKind.Body : CellKind.Empty;

            case VectorShapeKind.Polygon:
                return CoverPolygon(s.PolygonPoints, p, s.HasOutline ? MathF.Max(Thinnest, edge * 0.5f) : 0f);

            case VectorShapeKind.Ring:
                {
                    Vector2 q = Turn(p - s.P0, -s.RotRad);
                    float half = MathF.Max(Thinnest, s.Thickness * 0.5f);
                    return Oval(q, s.P1.X + half, s.P1.Y + half) <= 1f && Oval(q, s.P1.X - half, s.P1.Y - half) >= 1f
                        ? CellKind.Body
                        : CellKind.Empty;
                }

            default:
                return CellKind.Empty;
        }
    }

    private static float Oval(Vector2 q, float rx, float ry)
    {
        if (rx <= 0f || ry <= 0f)
        {
            return float.MaxValue;
        }

        float x = q.X / rx;
        float y = q.Y / ry;
        return (x * x) + (y * y);
    }

    private static float Distance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 along = b - a;
        float length = along.LengthSquared();
        float t = length > 0f ? Math.Clamp(Vector2.Dot(p - a, along) / length, 0f, 1f) : 0f;
        return Vector2.Distance(p, a + (along * t));
    }

    private static CellKind CoverPolygon(Vector2[]? points, Vector2 p, float halfStroke)
    {
        if (points is null || points.Length < 3)
        {
            return CellKind.Empty;
        }

        bool positive = false;
        bool negative = false;
        float nearest = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            float cross = ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
            positive |= cross > 0f;
            negative |= cross < 0f;
            nearest = MathF.Min(nearest, Distance(p, a, b));
        }

        return halfStroke > 0f && nearest <= halfStroke ? CellKind.Outline
            : positive && negative ? CellKind.Empty
            : CellKind.Body;
    }
}
