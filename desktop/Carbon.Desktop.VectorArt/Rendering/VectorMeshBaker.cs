// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Painting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Zero-allocation baker stamping compiled <c>[0..32]</c> tile vector blueprints (biome micro-details &amp; structures)
/// directly into static chunk VBOs via <see cref="ChunkMeshBuilder"/>.
/// </summary>
internal static class VectorMeshBaker
{
    private const int EllipseSegments = 10;

    // Vertices this close (in tile units) to the lowest point of a bending shape are its foot.
    private const float FootTolerance = 0.5f;

    // A rectangle turned less than this is stamped as not turned.
    private const float NoTurnRadians = 0.001f;
    private static readonly Vector2[] s_unitCircle = UnitCircle.Of(EllipseSegments);

    /// <summary>Stamps tile art on the tile at (<paramref name="tileWorldX"/>, <paramref name="tileWorldY"/>).</summary>
    public static void StampTileShapes(
        ChunkMeshBuilder builder,
        ReadOnlySpan<CompiledVectorShape> shapes,
        float tileWorldX,
        float tileWorldY,
        float tileSize,
        bool mirrorX = false,
        bool inWind = false)
    {
        BakePlacement at = BakePlacement.OnTile(tileWorldX, tileWorldY, tileSize, mirrorX, inWind);
        Stamp(builder, shapes, in at);
    }

    /// <summary>
    /// Stamps art authored over a <paramref name="tilesWide"/> × <paramref name="tilesHigh"/> footprint
    /// (<c>[0..32·w] × [0..32·h]</c>) at a structure anchor, turned by <paramref name="turns"/> clockwise quarter turns
    /// (<c>StructureRotation</c>): one turn maps the authored footprint onto an <c>h × w</c> one.
    /// </summary>
    public static void StampFootprintShapes(
        ChunkMeshBuilder builder,
        ReadOnlySpan<CompiledVectorShape> shapes,
        float anchorWorldX,
        float anchorWorldY,
        float tileSize,
        int tilesWide,
        int tilesHigh,
        int turns,
        bool inWind = false)
    {
        BakePlacement at = BakePlacement.OverFootprint(anchorWorldX, anchorWorldY, tileSize, tilesWide, tilesHigh, turns, inWind);
        Stamp(builder, shapes, in at);
    }

    // Every shape is reduced to triangles in authored units and then placed, so mirrored and turned shapes stay exact.
    private static void Stamp(ChunkMeshBuilder builder, ReadOnlySpan<CompiledVectorShape> shapes, in BakePlacement at)
    {
        // What hangs shares one line and one hem, so that a stripe or a sign moves with the cloth under it.
        (float line, float hem) = at.InWind ? Hanging(shapes) : default;
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape s = ref shapes[i];
            int first = builder.VertexCount;
            switch (s.Kind)
            {
                case VectorShapeKind.Rect:
                    StampRect(builder, in at, in s);
                    break;

                case VectorShapeKind.Ellipse:
                    StampEllipse(builder, in at, in s);
                    break;

                case VectorShapeKind.Polygon:
                    StampPolygon(builder, in at, in s);
                    break;

                case VectorShapeKind.Capsule:
                    Vector2 a = at.Map(s.P0);
                    Vector2 b = at.Map(s.P1);
                    if (s.HasOutline)
                    {
                        StampQuadLine(builder, a, b, (s.Thickness * at.Scale) + (s.OutlineThickness * at.Scale * 1.4f), s.OutlineColor, capEnds: true);
                    }

                    StampQuadLine(builder, a, b, s.Thickness * at.Scale, s.Color, capEnds: true);
                    break;

                case VectorShapeKind.Line:
                    StampQuadLine(builder, at.Map(s.P0), at.Map(s.P1), s.Thickness * at.Scale, s.Color, capEnds: false);
                    break;

                case VectorShapeKind.Ring:
                    StampRing(builder, at.Map(s.P0), s.P1.X * at.Scale, s.Thickness * at.Scale, s.Color);
                    break;

                default:
                    break;
            }

            if (s.Bend && at.Bends)
            {
                builder.BendAboveFoot(first, FootTolerance * at.Scale);
            }
            else if (s.Hangs && hem > line)
            {
                builder.HangBelow(first, at.Map(new Vector2(0f, line)), at.Turn(new Vector2(0f, hem - line)));
            }
        }
    }

    // The highest and the lowest of the shapes that hang, as authored; both zero where none does.
    private static (float Line, float Hem) Hanging(ReadOnlySpan<CompiledVectorShape> shapes)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (ref readonly CompiledVectorShape shape in shapes)
        {
            if (shape.Hangs)
            {
                shape.Grow(ref min, ref max);
            }
        }

        return max.Y > min.Y ? (min.Y, max.Y) : default;
    }

    private static void StampRect(ChunkMeshBuilder builder, in BakePlacement at, in CompiledVectorShape s)
    {
        Vector2 half = s.P1 * 0.5f;
        Vector2 centre = s.P0 + half;
        bool turned = MathF.Abs(s.RotRad) >= NoTurnRadians;
        if (s.HasOutline)
        {
            Vector2 padded = half + new Vector2(s.OutlineThickness);
            if (turned)
            {
                StampTurnedQuad(builder, in at, centre, padded, s.RotRad, s.OutlineColor);
            }
            else
            {
                StampUprightQuad(builder, in at, centre - padded, centre + padded, s.OutlineColor);
            }
        }

        if (turned)
        {
            StampTurnedQuad(builder, in at, centre, half, s.RotRad, s.Color);
        }
        else
        {
            StampUprightQuad(builder, in at, s.P0, s.P0 + s.P1, s.Color);
        }
    }

    // Mirrors and quarter turns keep an upright rectangle upright: two opposite corners give it.
    private static void StampUprightQuad(ChunkMeshBuilder builder, in BakePlacement at, Vector2 from, Vector2 to, ColorRgba col)
    {
        Vector2 a = at.Map(from);
        Vector2 b = at.Map(to);
        Vector2 min = Vector2.Min(a, b);
        Vector2 size = Vector2.Max(a, b) - min;
        builder.AddRectangle(new RectangleF(min.X, min.Y, size.X, size.Y), col);
    }

    private static void StampTurnedQuad(ChunkMeshBuilder builder, in BakePlacement at, Vector2 c, Vector2 half, float radians, ColorRgba col)
    {
        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);
        float hw = half.X;
        float hh = half.Y;
        Vector2 p0 = at.Map(new Vector2(c.X + (-hw * cos) - (-hh * sin), c.Y + (-hw * sin) + (-hh * cos)));
        Vector2 p1 = at.Map(new Vector2(c.X + (hw * cos) - (-hh * sin), c.Y + (hw * sin) + (-hh * cos)));
        Vector2 p2 = at.Map(new Vector2(c.X + (hw * cos) - (hh * sin), c.Y + (hw * sin) + (hh * cos)));
        Vector2 p3 = at.Map(new Vector2(c.X + (-hw * cos) - (hh * sin), c.Y + (-hw * sin) + (hh * cos)));
        builder.AddTriangle(p0, p1, p2, col);
        builder.AddTriangle(p0, p2, p3, col);
    }

    private static void StampEllipse(ChunkMeshBuilder builder, in BakePlacement at, in CompiledVectorShape s)
    {
        if (s.HasOutline)
        {
            StampFan(builder, in at, s.P0, s.P1 + new Vector2(s.OutlineThickness), s.RotRad, s.OutlineColor);
        }

        StampFan(builder, in at, s.P0, s.P1, s.RotRad, s.Color);
    }

    private static void StampFan(ChunkMeshBuilder builder, in BakePlacement at, Vector2 c, Vector2 radii, float radians, ColorRgba col)
    {
        float cos = MathF.Cos(radians);
        float sin = MathF.Sin(radians);
        Vector2 centre = at.Map(c);

        // The ellipse's two half axes in the world: a corner is one sum of them, and each is used twice.
        Vector2 major = at.Turn(new Vector2(cos, sin) * radii.X);
        Vector2 minor = at.Turn(new Vector2(-sin, cos) * radii.Y);
        Vector2 previous = centre + major;
        for (int i = 1; i <= EllipseSegments; i++)
        {
            Vector2 u = s_unitCircle[i % EllipseSegments];
            Vector2 next = centre + (major * u.X) + (minor * u.Y);
            builder.AddTriangle(centre, previous, next, col);
            previous = next;
        }
    }

    private static void StampPolygon(ChunkMeshBuilder builder, in BakePlacement at, in CompiledVectorShape s)
    {
        Vector2[]? pts = s.PolygonPoints;
        if (pts is null || pts.Length < 3)
        {
            return;
        }

        Vector2 v0 = at.Map(pts[0]);
        for (int i = 1; i < pts.Length - 1; i++)
        {
            builder.AddTriangle(v0, at.Map(pts[i]), at.Map(pts[i + 1]), s.Color);
        }

        if (s.HasOutline)
        {
            float thick = MathF.Max(0.8f, s.OutlineThickness * at.Scale);
            for (int i = 0; i < pts.Length; i++)
            {
                StampQuadLine(builder, at.Map(pts[i]), at.Map(pts[(i + 1) % pts.Length]), thick, s.OutlineColor, capEnds: false);
            }
        }
    }

    private static void StampQuadLine(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float thickness, ColorRgba col, bool capEnds)
    {
        Vector2 delta = b - a;
        float len = delta.Length();
        if (len <= 0.0001f)
        {
            return;
        }

        Vector2 dir = delta / len;
        Vector2 perp = new(-dir.Y * (thickness * 0.5f), dir.X * (thickness * 0.5f));
        Vector2 p0 = a + perp;
        Vector2 p1 = b + perp;
        Vector2 p2 = b - perp;
        Vector2 p3 = a - perp;
        builder.AddTriangle(p0, p1, p2, col);
        builder.AddTriangle(p0, p2, p3, col);

        if (capEnds)
        {
            float r = thickness * 0.5f;
            builder.AddTriangle(p0, p3, a - (dir * r), col);
            builder.AddTriangle(p1, p2, b + (dir * r), col);
        }
    }

    private static void StampRing(ChunkMeshBuilder builder, Vector2 center, float radius, float thickness, ColorRgba col)
    {
        float rInner = MathF.Max(0.4f, radius - (thickness * 0.5f));
        float rOuter = radius + (thickness * 0.5f);
        for (int i = 0; i < EllipseSegments; i++)
        {
            Vector2 u0 = s_unitCircle[i];
            Vector2 u1 = s_unitCircle[(i + 1) % EllipseSegments];
            Vector2 i0 = center + (u0 * rInner);
            Vector2 o0 = center + (u0 * rOuter);
            Vector2 o1 = center + (u1 * rOuter);
            Vector2 i1 = center + (u1 * rInner);
            builder.AddTriangle(i0, o0, o1, col);
            builder.AddTriangle(i0, o1, i1, col);
        }
    }
}
