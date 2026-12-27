// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.ArtStudio.Rendering;

/// <summary>
/// Paints compiled <see cref="CompiledVectorShape"/> lists for props, structures, and biomes using Carbon's exact
/// cel-band ramp (<see cref="CompiledVectorShape.LightBand"/> / <see cref="CompiledVectorShape.DarkBand"/>).
/// </summary>
internal static class CompiledShapeDrawer
{
    private const int EllipsePts = 12;
    private const int RingPts = 16;
    private const float DarkShare = 0.25f;
    private static readonly Vector2[] s_ellipse = BuildCircle(EllipsePts);
    private static readonly Vector2[] s_ring = BuildCircle(RingPts);

    public static void DrawProp(
        GeometryBatch batch, CompiledPropArt prop, Vector2 groundOrigin, float scale, int variantIndex = 0, bool silhouette = false)
    {
        int bodyIdx = 0;
        int varIdx = Math.Clamp(variantIndex, 0, prop.GroundBodies[bodyIdx].Length - 1);
        CompiledVectorShape[] ground = prop.GroundBodies[bodyIdx][varIdx];
        float footY = MeasureFootY(ground);

        Vector2 origin = groundOrigin - new Vector2(0f, footY * scale);
        DrawShapes(batch, ground, origin, scale, silhouette);

        if (prop.HasCanopy && prop.CanopyCrowns.Length > 0)
        {
            int crownIdx = Math.Clamp(variantIndex, 0, prop.CanopyCrowns.Length - 1);
            int crownVarIdx = Math.Clamp(variantIndex, 0, prop.CanopyCrowns[crownIdx].Length - 1);
            DrawShapes(batch, prop.CanopyCrowns[crownIdx][crownVarIdx], origin, scale, silhouette);
        }
    }

    public static void DrawPropRemnant(GeometryBatch batch, CompiledPropArt prop, Vector2 groundOrigin, float scale, int variantIndex = 0)
    {
        if (prop.RemnantVariants.Length == 0)
        {
            return;
        }

        int varIdx = Math.Clamp(variantIndex, 0, prop.RemnantVariants.Length - 1);
        CompiledVectorShape[] rem = prop.RemnantVariants[varIdx];
        float footY = MeasureFootY(rem);
        Vector2 origin = groundOrigin - new Vector2(0f, footY * scale);
        DrawShapes(batch, rem, origin, scale, silhouette: false);
    }

    public static void DrawStructure(
        GeometryBatch batch, Vector2 topLeft, float tileScale, ReadOnlySpan<CompiledVectorShape> shapes, bool silhouette = false) =>
        DrawShapes(batch, shapes, topLeft, tileScale, silhouette);

    public static void DrawBiomeTile(
        GeometryBatch batch, CompiledBiomeArt biome, Vector2 topLeft, float tileSize, int variantIndex, bool silhouette = false)
    {
        float scale = tileSize / 32f;
        batch.FillRectangle(new RectangleF(topLeft.X, topLeft.Y, tileSize, tileSize), biome.GroundColor);
        if (biome.DetailVariants.Length > 0)
        {
            CompiledVectorShape[] detail = biome.DetailVariants[variantIndex % biome.DetailVariants.Length];
            DrawShapes(batch, detail, topLeft, scale, silhouette);
        }
    }

    public static void DrawShapes(GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 origin, float scale, bool silhouette)
    {
        for (int i = 0; i < shapes.Length; i++)
        {
            DrawShape(batch, in shapes[i], origin, scale, silhouette);
        }
    }

    public static void DrawShape(GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, bool silhouette)
    {
        ColorRgba fill = silhouette ? new ColorRgba(10, 14, 23, s.Color.A) : s.Color;
        ColorRgba outline = silhouette ? new ColorRgba(10, 14, 23, s.OutlineColor.A) : s.OutlineColor;

        switch (s.Kind)
        {
            case VectorShapeKind.Ellipse:
                DrawEllipse(batch, in s, origin, scale, fill, outline, silhouette);
                break;

            case VectorShapeKind.Rect:
                DrawRect(batch, in s, origin, scale, fill, outline, silhouette);
                break;

            case VectorShapeKind.Polygon:
                DrawPolygon(batch, in s, origin, scale, fill, outline, silhouette);
                break;

            case VectorShapeKind.Capsule:
                DrawCapsule(batch, in s, origin, scale, fill, outline);
                break;

            case VectorShapeKind.Line:
                batch.DrawLine(origin + (s.P0 * scale), origin + (s.P1 * scale), fill, MathF.Max(1f, s.Thickness * scale));
                break;

            case VectorShapeKind.Ring:
                DrawRing(batch, in s, origin, scale, fill);
                break;

            default:
                break;
        }
    }

    private static void DrawCapsule(GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, ColorRgba fill, ColorRgba outline)
    {
        Vector2 a = origin + (s.P0 * scale);
        Vector2 b = origin + (s.P1 * scale);
        float w = s.Thickness * scale;
        if (s.HasOutline)
        {
            float ow = w + (s.OutlineThickness * scale * 1.4f);
            batch.DrawLine(a, b, outline, ow);
            batch.FillCircle(a, ow * 0.5f, outline, 10);
            batch.FillCircle(b, ow * 0.5f, outline, 10);
        }

        batch.DrawLine(a, b, fill, w);
        batch.FillCircle(a, w * 0.5f, fill, 10);
        batch.FillCircle(b, w * 0.5f, fill, 10);
    }

    private static void DrawRing(GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, ColorRgba fill)
    {
        float pixel = MathF.Max(1f, batch.MinLineThickness);
        float half = MathF.Max(pixel, s.Thickness * scale) * 0.5f / MathF.Max(scale, 1e-4f);
        Span<Vector2> outer = stackalloc Vector2[RingPts];
        Span<Vector2> inner = stackalloc Vector2[RingPts];
        float cos = MathF.Cos(s.RotRad);
        float sin = MathF.Sin(s.RotRad);
        for (int i = 0; i < RingPts; i++)
        {
            Vector2 u = s_ring[i];
            Vector2 far = Turn(u.X * (s.P1.X + half), u.Y * (s.P1.Y + half), cos, sin) + s.P0;
            Vector2 near = Turn(u.X * MathF.Max(0f, s.P1.X - half), u.Y * MathF.Max(0f, s.P1.Y - half), cos, sin) + s.P0;
            outer[i] = origin + (far * scale);
            inner[i] = origin + (near * scale);
        }

        Span<Vector2> quad = stackalloc Vector2[4];
        for (int i = 0; i < RingPts; i++)
        {
            int next = (i + 1) % RingPts;
            quad[0] = outer[i];
            quad[1] = outer[next];
            quad[2] = inner[next];
            quad[3] = inner[i];
            batch.FillConvexPolygon(quad, fill);
        }
    }

    private static void DrawEllipse(
        GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, ColorRgba fill, ColorRgba outline, bool flat)
    {
        Span<Vector2> pts = stackalloc Vector2[EllipsePts];
        float cos = MathF.Cos(s.RotRad);
        float sin = MathF.Sin(s.RotRad);

        if (s.HasOutline)
        {
            Vector2 rOut = new(s.P1.X + s.OutlineThickness, s.P1.Y + s.OutlineThickness);
            for (int i = 0; i < EllipsePts; i++)
            {
                Vector2 u = s_ellipse[i];
                Vector2 local = s.P0 + Turn(u.X * rOut.X, u.Y * rOut.Y, cos, sin);
                pts[i] = origin + (local * scale);
            }

            batch.FillConvexPolygon(pts, outline);
        }

        for (int i = 0; i < EllipsePts; i++)
        {
            Vector2 u = s_ellipse[i];
            Vector2 local = s.P0 + Turn(u.X * s.P1.X, u.Y * s.P1.Y, cos, sin);
            pts[i] = origin + (local * scale);
        }

        FillBanded(batch, in s, pts, fill, flat);
    }

    private static void DrawRect(
        GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, ColorRgba fill, ColorRgba outline, bool flat)
    {
        Span<Vector2> quad = stackalloc Vector2[4];
        Vector2 c = s.P0 + (s.P1 * 0.5f);
        float hw = s.P1.X * 0.5f;
        float hh = s.P1.Y * 0.5f;
        float cos = MathF.Cos(s.RotRad);
        float sin = MathF.Sin(s.RotRad);

        if (s.HasOutline)
        {
            float pad = s.OutlineThickness;
            FillQuad(quad, c, hw + pad, hh + pad, cos, sin, origin, scale);
            batch.FillConvexPolygon(quad, outline);
        }

        FillQuad(quad, c, hw, hh, cos, sin, origin, scale);
        FillBanded(batch, in s, quad, fill, flat);
    }

    private static void DrawPolygon(
        GeometryBatch batch, in CompiledVectorShape s, Vector2 origin, float scale, ColorRgba fill, ColorRgba outline, bool flat)
    {
        if (s.PolygonPoints is not { Length: >= 3 } raw)
        {
            return;
        }

        Span<Vector2> pts = stackalloc Vector2[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            pts[i] = origin + (raw[i] * scale);
        }

        FillBanded(batch, in s, pts, fill, flat);
        if (s.HasOutline)
        {
            float stroke = MathF.Max(1f, s.OutlineThickness * scale);
            for (int i = 0; i < pts.Length; i++)
            {
                batch.DrawLine(pts[i], pts[(i + 1) % pts.Length], outline, stroke);
            }
        }
    }

    private static void FillBanded(GeometryBatch batch, in CompiledVectorShape s, ReadOnlySpan<Vector2> pts, ColorRgba fill, bool flat)
    {
        if (flat || s.Shade <= 0f || pts.Length > GeometryBatch.MaxBandedVertices)
        {
            batch.FillConvexPolygon(pts, fill);
            return;
        }

        batch.FillConvexPolygonBanded(pts, s.LightBand, fill, s.DarkBand, darkFrac: DarkShare);
    }

    private static void FillQuad(Span<Vector2> quad, Vector2 c, float hw, float hh, float cos, float sin, Vector2 origin, float scale)
    {
        quad[0] = origin + ((c + Turn(-hw, -hh, cos, sin)) * scale);
        quad[1] = origin + ((c + Turn(hw, -hh, cos, sin)) * scale);
        quad[2] = origin + ((c + Turn(hw, hh, cos, sin)) * scale);
        quad[3] = origin + ((c + Turn(-hw, hh, cos, sin)) * scale);
    }

    private static float MeasureFootY(CompiledVectorShape[] shapes)
    {
        int start = shapes.Length > 0 && shapes[0].Kind == VectorShapeKind.Ellipse && shapes[0].Color.A < 64 ? 1 : 0;
        float maxY = 0f;
        for (int i = start; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape s = ref shapes[i];
            if (s.PolygonPoints is { } pts)
            {
                foreach (Vector2 p in pts)
                {
                    maxY = MathF.Max(maxY, p.Y);
                }
            }
            else if (s.Kind == VectorShapeKind.Capsule)
            {
                maxY = MathF.Max(maxY, MathF.Max(s.P0.Y, s.P1.Y));
            }
            else
            {
                float bottom = s.Kind == VectorShapeKind.Ellipse ? s.P0.Y + s.P1.Y : s.P0.Y + s.P1.Y;
                maxY = MathF.Max(maxY, bottom);
            }
        }

        return maxY;
    }

    private static Vector2 Turn(float x, float y, float cos, float sin) => new((x * cos) - (y * sin), (x * sin) + (y * cos));

    private static Vector2[] BuildCircle(int count)
    {
        Vector2[] pts = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float angle = i * MathF.Tau / count;
            pts[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }

        return pts;
    }
}
