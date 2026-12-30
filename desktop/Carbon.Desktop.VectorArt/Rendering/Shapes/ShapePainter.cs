// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.Intrinsics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// The one place that turns the six kinds of shape into triangles for the batch of a frame. It knows where the shape lies
/// and what it is painted in, and no palette, rig, item or prop.
/// </summary>
internal static class ShapePainter
{
    private const int EllipsePts = 12;
    private const float DarkShare = 0.25f;
    private const int RingPts = 16;
    private static readonly Vector2[] s_unitCircle = UnitCircle.Of(EllipsePts);
    private static readonly float[] s_ellipseX = Array.ConvertAll(s_unitCircle, corner => corner.X);
    private static readonly float[] s_ellipseY = Array.ConvertAll(s_unitCircle, corner => corner.Y);
    private static readonly float[] s_ellipseXBack = Backwards(s_ellipseX);
    private static readonly float[] s_ellipseYBack = Backwards(s_ellipseY);
    private static readonly Vector2[] s_ringCircle = UnitCircle.Of(RingPts);

    /// <summary>Paints <paramref name="s"/> where <paramref name="at"/> says.</summary>
    /// <param name="batch">The frame's batch.</param>
    /// <param name="s">The shape.</param>
    /// <param name="at">Where it lies.</param>
    /// <param name="ink">Its colours.</param>
    /// <param name="jaw">Whether it is the skin under the jaw of a profile, which takes one art pixel of shade.</param>
    public static void Paint(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, in ShapeInk ink, bool jaw = false)
    {
        switch (s.Kind)
        {
            case VectorShapeKind.Ellipse:
                Ellipse(batch, in s, in at, in ink, jaw);
                break;

            case VectorShapeKind.Rect:
                Rect(batch, in s, in at, in ink);
                break;

            case VectorShapeKind.Polygon:
                Polygon(batch, in s, in at, in ink);
                break;

            case VectorShapeKind.Capsule:
                Capsule(batch, in s, in at, in ink);
                break;

            case VectorShapeKind.Line:
                batch.DrawLine(at.Place(s.P0), at.Place(s.P1), ink.Fill, MathF.Max(1f, s.Thickness * MathF.Abs(at.ScaleX)));
                break;

            case VectorShapeKind.Ring:
                Ring(batch, in s, in at, ink.Fill);
                break;

            default:
                break;
        }
    }

    private static void Capsule(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, in ShapeInk ink)
    {
        Vector2 a = at.Place(s.P0);
        Vector2 b = at.Place(s.P1);
        float w = s.Thickness * MathF.Abs(at.ScaleX);
        if (s.HasOutline)
        {
            float ow = w + (s.OutlineThickness * MathF.Abs(at.ScaleX) * 1.4f);
            batch.DrawLine(a, b, ink.Outline, ow);
            batch.FillCircle(a, ow * 0.5f, ink.Outline, 10);
            batch.FillCircle(b, ow * 0.5f, ink.Outline, 10);
        }

        if (!s.HasOutline || ink.Outline != ink.Fill)
        {
            batch.DrawLine(a, b, ink.Fill, w);
            batch.FillCircle(a, w * 0.5f, ink.Fill, 10);
            batch.FillCircle(b, w * 0.5f, ink.Fill, 10);
        }
    }

    // Sixteen quads between an outer and an inner ellipse, sharing their edges: no wedge at a corner, nothing blended twice.
    private static void Ring(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, ColorRgba colour)
    {
        float scale = MathF.Max(MathF.Abs(at.ScaleX), 1e-4f);
        float pixel = MathF.Max(1f, batch.MinLineThickness);
        float half = MathF.Max(pixel, s.Thickness * scale) * 0.5f / scale;
        Span<Vector2> outer = stackalloc Vector2[RingPts];
        Span<Vector2> inner = stackalloc Vector2[RingPts];
        float cosL = MathF.Cos(s.RotRad);
        float sinL = MathF.Sin(s.RotRad);
        for (int i = 0; i < RingPts; i++)
        {
            Vector2 u = s_ringCircle[i];
            Vector2 far = Turn(u.X * (s.P1.X + half), u.Y * (s.P1.Y + half), cosL, sinL) + s.P0;
            Vector2 near = Turn(u.X * MathF.Max(0f, s.P1.X - half), u.Y * MathF.Max(0f, s.P1.Y - half), cosL, sinL) + s.P0;
            outer[i] = at.Place(far);
            inner[i] = at.Place(near);
        }

        Span<Vector2> quad = stackalloc Vector2[4];
        for (int i = 0; i < RingPts; i++)
        {
            int next = (i + 1) % RingPts;
            quad[0] = outer[i];
            quad[1] = outer[next];
            quad[2] = inner[next];
            quad[3] = inner[i];
            batch.FillConvexPolygon(quad, colour);
        }
    }

    private static void Ellipse(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, in ShapeInk ink, bool jaw)
    {
        Span<Vector2> pts = stackalloc Vector2[EllipsePts];
        float cosL = MathF.Cos(s.RotRad);
        float sinL = MathF.Sin(s.RotRad);
        bool invertOrder = (at.ScaleX * at.ScaleY) < 0f;

        if (s.HasOutline)
        {
            Vector2 radii = new(s.P1.X + s.OutlineThickness, s.P1.Y + s.OutlineThickness);
            EllipseCorners(pts, s.P0, radii, new Vector2(cosL, sinL), invertOrder, in at);
            batch.FillConvexPolygon(pts, ink.Outline);
        }

        if (!s.HasOutline || !ink.Flat || ink.Outline != ink.Fill)
        {
            EllipseCorners(pts, s.P0, s.P1, new Vector2(cosL, sinL), invertOrder, in at);
            // Under the jaw of a profile one art pixel of shade is enough (1.5 design units without pixel art).
            float darkShare = jaw
                ? MathF.Min(DarkShare, batch.MinLineThickness > 0f ? batch.MinLineThickness / (2f * s.P1.Y * MathF.Abs(at.ScaleY)) : 1.5f / (2f * s.P1.Y))
                : DarkShare;
            Body(batch, in s, pts, in ink, in at, darkShare);
        }
    }

    /// <summary>Fills a body polygon with cel-shading bands, or flat when the shape opts out (<c>shade: 0</c>) or renders a solid tint silhouette.</summary>
    private static void Body(
        GeometryBatch batch, in CompiledVectorShape s, ReadOnlySpan<Vector2> pts, in ShapeInk ink, in ShapePlacement at, float darkShare = DarkShare)
    {
        if (ink.Flat || s.Shade <= 0f || pts.Length > GeometryBatch.MaxBandedVertices)
        {
            batch.FillConvexPolygon(pts, ink.Fill);
            return;
        }

        (ColorRgba top, ColorRgba bottom) = ShapeColouring.BandsOf(in s, ink.Fill);
        // The batch bands from the top of the screen; a figure that lies is shaded from its own head, as one that stands.
        if (at.IsLyingDown(out Vector2 down))
        {
            TurnedBands.Fill(batch, pts, down, new TurnedBands.Colours(top, ink.Fill, bottom), darkShare);
            return;
        }

        batch.FillConvexPolygonBanded(pts, top, ink.Fill, bottom, darkFrac: darkShare);
    }

    private static void EllipseCorners(Span<Vector2> pts, Vector2 center, Vector2 radii, Vector2 turn, bool invertOrder, in ShapePlacement at)
    {
        // Four corners at a time: a figure is mostly ellipses, and their corners were most of what it costs to draw.
        ReadOnlySpan<float> xs = invertOrder ? s_ellipseXBack : s_ellipseX;
        ReadOnlySpan<float> ys = invertOrder ? s_ellipseYBack : s_ellipseY;
        for (int i = 0; i < EllipsePts; i += Vector128<float>.Count)
        {
            Vector128<float> lx = Vector128.Create(xs.Slice(i, 4)) * radii.X;
            Vector128<float> ly = Vector128.Create(ys.Slice(i, 4)) * radii.Y;
            (Vector128<float> x, Vector128<float> y) = at.Place(
                Vector128.Create(center.X) + (lx * turn.X) - (ly * turn.Y),
                Vector128.Create(center.Y) + (lx * turn.Y) + (ly * turn.X));
            Span<Vector2> four = pts.Slice(i, 4);
            four[0] = new Vector2(x.GetElement(0), y.GetElement(0));
            four[1] = new Vector2(x.GetElement(1), y.GetElement(1));
            four[2] = new Vector2(x.GetElement(2), y.GetElement(2));
            four[3] = new Vector2(x.GetElement(3), y.GetElement(3));
        }
    }

    private static void Rect(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, in ShapeInk ink)
    {
        Span<Vector2> quad = stackalloc Vector2[4];
        Vector2 c = new(s.P0.X + (s.P1.X * 0.5f), s.P0.Y + (s.P1.Y * 0.5f));
        float hw = s.P1.X * 0.5f;
        float hh = s.P1.Y * 0.5f;
        float cosL = MathF.Cos(s.RotRad);
        float sinL = MathF.Sin(s.RotRad);

        if (s.HasOutline)
        {
            float pad = s.OutlineThickness;
            QuadCorners(quad, c, new Vector2(hw + pad, hh + pad), new Vector2(cosL, sinL), in at);
            batch.FillConvexPolygon(quad, ink.Outline);
        }

        if (!s.HasOutline || !ink.Flat || ink.Outline != ink.Fill)
        {
            QuadCorners(quad, c, new Vector2(hw, hh), new Vector2(cosL, sinL), in at);
            Body(batch, in s, quad, in ink, in at);
        }
    }

    private static void QuadCorners(Span<Vector2> quad, Vector2 c, Vector2 half, Vector2 turn, in ShapePlacement at)
    {
        quad[0] = at.Place(RotateOffset(c, -half.X, -half.Y, turn));
        quad[1] = at.Place(RotateOffset(c, half.X, -half.Y, turn));
        quad[2] = at.Place(RotateOffset(c, half.X, half.Y, turn));
        quad[3] = at.Place(RotateOffset(c, -half.X, half.Y, turn));
    }

    private static void Polygon(GeometryBatch batch, in CompiledVectorShape s, in ShapePlacement at, in ShapeInk ink)
    {
        Vector2[]? rawPts = s.PolygonPoints;
        if (rawPts is null || rawPts.Length < 3)
        {
            return;
        }

        Span<Vector2> pts = stackalloc Vector2[rawPts.Length];
        for (int i = 0; i < rawPts.Length; i++)
        {
            pts[i] = at.Place(rawPts[i]);
        }

        Body(batch, in s, pts, in ink, in at);
        if (s.HasOutline)
        {
            float stroke = MathF.Max(1f, s.OutlineThickness * MathF.Abs(at.ScaleX));
            for (int i = 0; i < pts.Length; i++)
            {
                batch.DrawLine(pts[i], pts[(i + 1) % pts.Length], ink.Outline, stroke);
            }
        }
    }

    private static float[] Backwards(float[] values)
    {
        float[] turned = [.. values];
        Array.Reverse(turned);
        return turned;
    }

    private static Vector2 Turn(float x, float y, float cos, float sin) => new((x * cos) - (y * sin), (x * sin) + (y * cos));

    private static Vector2 RotateOffset(Vector2 c, float dx, float dy, Vector2 turn) =>
        new(c.X + (dx * turn.X) - (dy * turn.Y), c.Y + (dx * turn.Y) + (dy * turn.X));
}
