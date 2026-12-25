// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Paints compiled vector shapes: a rig pass on its posed bones, a single shape, or an item's art.
/// </summary>
internal static class RigShapePainter
{
    private const int EllipsePts = 12;
    private const float FarSideMix = 0.25f;
    private const float DarkShare = 0.25f;
    private const int RingPts = 16;
    private static readonly Vector2[] s_unitCircle = BuildUnitCircle(EllipsePts);
    private static readonly Vector2[] s_ringCircle = BuildUnitCircle(RingPts);

    /// <summary>A colour on the far side of a profile: a quarter of the way to the ink.</summary>
    internal static ColorRgba FarSide(ColorRgba c) => new(
        (byte)(c.R + ((RigSpace.Outline.R - c.R) * FarSideMix)),
        (byte)(c.G + ((RigSpace.Outline.G - c.G) * FarSideMix)),
        (byte)(c.B + ((RigSpace.Outline.B - c.B) * FarSideMix)),
        c.A);

    /// <summary>Draws one shape of a prop or structure whose bone pivot is the origin.</summary>
    internal static void DrawShapeAt(
        GeometryBatch batch,
        in CompiledVectorShape s,
        in BonePose pose,
        Vector2 origin,
        float sx,
        float sy,
        float hitFlash = 0f,
        byte alpha = 255) =>
        DrawSingleShape(batch, in s, Vector2.Zero, in pose, origin, sx, sy, hitFlash, default, false, alpha);

    /// <summary>
    /// Draws an inventory or UI item vector icon centered at <paramref name="center"/> scaled cleanly to <paramref name="targetSize"/>.
    /// </summary>
    internal static void DrawItemIcon(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float targetSize,
        float rotationRad = 0f,
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);

        // Item shapes span roughly [-10..10] -> 20 design units diameter.
        float scale = targetSize / 20f;
        BonePose rootPose = new() { RotRad = rotationRad, ScaleX = 1f, ScaleY = 1f };

        for (int i = 0; i < item.Shapes.Length; i++)
        {
            DrawSingleShape(batch, in item.Shapes[i], Vector2.Zero, in rootPose, center, scale, scale, hitFlash: 0f, alpha: alpha);
        }
    }

    /// <summary>
    /// Draws <paramref name="item"/>'s shapes centred on <paramref name="center"/> (design units times
    /// <paramref name="scale"/>, rotated by <paramref name="rotationRad"/>) recoloured by <paramref name="tint"/>. When
    /// <paramref name="sweep"/> is active, each shape is lifted toward white by how close its anchor lies to the moving
    /// light band, so a sheen visibly travels across the item itself (prompt #19). Allocates nothing.
    /// </summary>
    internal static void DrawItemShapes(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        in ItemArtTint tint,
        in ItemLightSweep sweep = default,
        byte alpha = 255)
    {
        BonePose rootPose = new() { RotRad = rotationRad, ScaleX = 1f, ScaleY = 1f };
        for (int i = 0; i < item.Shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref item.Shapes[i];
            if (sweep.IsActive)
            {
                ItemArtTint lit = tint.WithBrighten(MathF.Max(tint.Brighten, sweep.LiftAt(ShapeAnchor(in shape))));
                DrawSingleShape(batch, in shape, Vector2.Zero, in rootPose, center, scale, scale, hitFlash: 0f, alpha: alpha, tint: in lit);
            }
            else
            {
                DrawSingleShape(batch, in shape, Vector2.Zero, in rootPose, center, scale, scale, hitFlash: 0f, alpha: alpha, tint: in tint);
            }
        }
    }

    /// <summary>Gets a representative point of <paramref name="shape"/> in design units (its centre, or its vertex mean).</summary>
    internal static Vector2 ShapeAnchor(in CompiledVectorShape shape)
    {
        if (shape.Kind == VectorShapeKind.Polygon && shape.PolygonPoints is { Length: > 0 } points)
        {
            Vector2 sum = Vector2.Zero;
            for (int i = 0; i < points.Length; i++)
            {
                sum += points[i];
            }

            return sum / points.Length;
        }

        return shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line ? (shape.P0 + shape.P1) * 0.5f : shape.P0;
    }

    internal static void DrawPassShapes(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<CompiledVectorShape> shapes,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isSide,
        bool isNorth,
        bool capePass,
        float hitFlash,
        CharacterPalette palette,
        bool supportsModularHuman,
        byte alpha,
        RigOverlay overlays,
        ArmLayer layer = default,
        bool? headgear = null)
    {
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (isNorth)
            {
                bool isCapeShape = shape.Bone == VectorBoneId.Cape;
                if (isCapeShape != capePass)
                {
                    continue;
                }
            }

            // A face goes between a figure and what it wears on its head: null takes both.
            if (!layer.Draws(shape.Bone) || (headgear is bool only && shape.Bone == VectorBoneId.Headgear != only))
            {
                continue;
            }

            bool visible = shape.Facing switch
            {
                VectorFacingFilter.South => isSouth,
                VectorFacingFilter.Side => isSide,
                VectorFacingFilter.North => isNorth,
                VectorFacingFilter.NotNorth => !isNorth,
                VectorFacingFilter.Any or _ => true,
            };
            if (!visible)
            {
                continue;
            }

            BonePose bonePose = bones[(int)shape.Bone];
            if (bonePose.ScaleX == 0f)
            {
                continue; // a bone scaled away draws nothing: a feathered oar, another picture of a sail
            }

            Vector2 bonePivot = rig.GetBonePivot(shape.Bone);
            bool far = isSide && supportsModularHuman && shape.Bone is VectorBoneId.ArmBack or VectorBoneId.LegLeft;
            bool jaw = isSide && shape.Bone == VectorBoneId.Head && shape.Role == VectorPaletteRole.Skin;
            DrawSingleShape(batch, in shape, bonePivot, in bonePose, origin, sx, sy, hitFlash, palette, supportsModularHuman, alpha, farSide: far, jaw: jaw, rank: overlays);
        }
    }

    private static void DrawSingleShape(
        GeometryBatch batch,
        in CompiledVectorShape s,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float hitFlash,
        CharacterPalette palette = default,
        bool supportsModularHuman = false,
        byte alpha = 255,
        in ItemArtTint tint = default,
        bool farSide = false,
        bool jaw = false,
        RigOverlay rank = RigOverlay.None)
    {
        ColorRgba baseCol = palette.ColorOf(in s, supportsModularHuman);
        if (farSide)
        {
            baseCol = FarSide(baseCol);
        }

        ColorRgba fill = HitFlash.Apply(baseCol, hitFlash);
        if (!tint.IsNone)
        {
            fill = tint.ApplyFill(fill);
        }

        if (alpha < 255)
        {
            fill = new ColorRgba(fill.R, fill.G, fill.B, (byte)(fill.A * alpha / 255));
        }

        ColorRgba outline = s.HasOutline ? HitFlash.Apply(RigRankLook.InkOutline(s.OutlineColor, rank), hitFlash * 0.45f) : default;
        if (s.HasOutline && !tint.IsNone)
        {
            outline = tint.ApplyOutline(outline);
        }

        if (s.HasOutline && alpha < 255)
        {
            outline = new ColorRgba(outline.R, outline.G, outline.B, (byte)(outline.A * alpha / 255));
        }
        float cosBone = MathF.Cos(bone.RotRad);
        float sinBone = MathF.Sin(bone.RotRad);
        bool flatFill = tint.Solid.A > 0;

        switch (s.Kind)
        {
            case VectorShapeKind.Ellipse:
                DrawEllipse(batch, in s, bonePivot, in bone, origin, sx, sy, cosBone, sinBone, fill, s.HasOutline, outline, flatFill, jaw);
                break;

            case VectorShapeKind.Rect:
                DrawRect(batch, in s, bonePivot, in bone, origin, sx, sy, cosBone, sinBone, fill, s.HasOutline, outline, flatFill);
                break;

            case VectorShapeKind.Polygon:
                DrawPolygon(batch, in s, bonePivot, in bone, origin, sx, sy, cosBone, sinBone, fill, s.HasOutline, outline, flatFill);
                break;

            case VectorShapeKind.Capsule:
                {
                    Vector2 a = RigSpace.Transform(s.P0, bonePivot, in bone, origin, sx, sy, cosBone, sinBone);
                    Vector2 b = RigSpace.Transform(s.P1, bonePivot, in bone, origin, sx, sy, cosBone, sinBone);
                    float w = s.Thickness * MathF.Abs(sx);
                    bool hasOutline = s.HasOutline;
                    if (hasOutline)
                    {
                        float ow = w + (s.OutlineThickness * MathF.Abs(sx) * 1.4f);
                        batch.DrawLine(a, b, outline, ow);
                        batch.FillCircle(a, ow * 0.5f, outline, 10);
                        batch.FillCircle(b, ow * 0.5f, outline, 10);
                    }

                    if (!hasOutline || outline != fill)
                    {
                        batch.DrawLine(a, b, fill, w);
                        batch.FillCircle(a, w * 0.5f, fill, 10);
                        batch.FillCircle(b, w * 0.5f, fill, 10);
                    }
                    break;
                }

            case VectorShapeKind.Line:
                {
                    Vector2 a = RigSpace.Transform(s.P0, bonePivot, in bone, origin, sx, sy, cosBone, sinBone);
                    Vector2 b = RigSpace.Transform(s.P1, bonePivot, in bone, origin, sx, sy, cosBone, sinBone);
                    batch.DrawLine(a, b, fill, MathF.Max(1f, s.Thickness * MathF.Abs(sx)));
                    break;
                }

            case VectorShapeKind.Ring:
                DrawRing(batch, in s, bonePivot, in bone, origin, sx, sy, cosBone, sinBone, fill);
                break;

            default:
                break;
        }
    }

    private static Vector2 Turn(float x, float y, float cos, float sin) => new((x * cos) - (y * sin), (x * sin) + (y * cos));

    // An ellipse: rx and ry, turned with the shape and its bone.
    private static void DrawRing(
        GeometryBatch batch,
        in CompiledVectorShape s,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB,
        ColorRgba colour)
    {
        // Sixteen quads between an outer and an inner ellipse, sharing their edges: no wedge at a corner, nothing blended twice.
        float scale = MathF.Max(MathF.Abs(sx), 1e-4f);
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
            outer[i] = RigSpace.Transform(far, bonePivot, in bone, origin, sx, sy, cosB, sinB);
            inner[i] = RigSpace.Transform(near, bonePivot, in bone, origin, sx, sy, cosB, sinB);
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

    private static void DrawEllipse(
        GeometryBatch batch,
        in CompiledVectorShape s,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB,
        ColorRgba fill,
        bool hasOutline,
        ColorRgba outline,
        bool flatFill,
        bool jaw)
    {
        Span<Vector2> pts = stackalloc Vector2[EllipsePts];
        float cosL = MathF.Cos(s.RotRad);
        float sinL = MathF.Sin(s.RotRad);
        bool invertOrder = (sx * sy) < 0f;

        if (hasOutline)
        {
            FillEllipseSpan(pts, s.P0, s.P1.X + s.OutlineThickness, s.P1.Y + s.OutlineThickness, cosL, sinL, invertOrder, bonePivot, in bone, origin, sx, sy, cosB, sinB);
            batch.FillConvexPolygon(pts, outline);
        }

        if (!hasOutline || !flatFill || outline != fill)
        {
            FillEllipseSpan(pts, s.P0, s.P1.X, s.P1.Y, cosL, sinL, invertOrder, bonePivot, in bone, origin, sx, sy, cosB, sinB);
            // Under the jaw of a profile one art pixel of shade is enough (1.5 design units without pixel art).
            float darkShare = jaw
                ? MathF.Min(DarkShare, batch.MinLineThickness > 0f ? batch.MinLineThickness / (2f * s.P1.Y * MathF.Abs(sy)) : 1.5f / (2f * s.P1.Y))
                : DarkShare;
            FillBodyPolygon(batch, in s, pts, fill, flatFill, darkShare);
        }
    }

    /// <summary>Fills a body polygon with cel-shading bands, or flat when the shape opts out (<c>shade: 0</c>) or renders a solid tint silhouette.</summary>
    private static void FillBodyPolygon(GeometryBatch batch, in CompiledVectorShape s, ReadOnlySpan<Vector2> pts, ColorRgba fill, bool flatFill, float darkShare = DarkShare)
    {
        if (flatFill || s.Shade <= 0f || pts.Length > GeometryBatch.MaxBandedVertices)
        {
            batch.FillConvexPolygon(pts, fill);
            return;
        }

        // Only a tinted, flashing or recoloured fill needs its bands derived again.
        bool skin = s.Role is VectorPaletteRole.Skin or VectorPaletteRole.SkinShadow;
        (ColorRgba top, ColorRgba bottom) = fill == s.Color
            ? (s.LightBand, s.DarkBand)
            : skin ? ShadeRamp.ForSkin(fill, s.Shade) : ShadeRamp.For(fill, s.Shade);
        batch.FillConvexPolygonBanded(pts, top, fill, bottom, darkFrac: darkShare);
    }

    private static void FillEllipseSpan(
        Span<Vector2> pts,
        Vector2 center,
        float rx,
        float ry,
        float cosL,
        float sinL,
        bool invertOrder,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB)
    {
        for (int i = 0; i < EllipsePts; i++)
        {
            Vector2 u = s_unitCircle[invertOrder ? (EllipsePts - 1 - i) : i];
            float lx = u.X * rx;
            float ly = u.Y * ry;
            Vector2 local = new(center.X + (lx * cosL) - (ly * sinL), center.Y + (lx * sinL) + (ly * cosL));
            pts[i] = RigSpace.Transform(local, bonePivot, in bone, origin, sx, sy, cosB, sinB);
        }
    }

    private static void DrawRect(
        GeometryBatch batch,
        in CompiledVectorShape s,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB,
        ColorRgba fill,
        bool hasOutline,
        ColorRgba outline,
        bool flatFill)
    {
        Span<Vector2> quad = stackalloc Vector2[4];
        Vector2 c = new(s.P0.X + (s.P1.X * 0.5f), s.P0.Y + (s.P1.Y * 0.5f));
        float hw = s.P1.X * 0.5f;
        float hh = s.P1.Y * 0.5f;
        float cosL = MathF.Cos(s.RotRad);
        float sinL = MathF.Sin(s.RotRad);

        if (hasOutline)
        {
            float pad = s.OutlineThickness;
            FillQuadSpan(quad, c, hw + pad, hh + pad, cosL, sinL, bonePivot, in bone, origin, sx, sy, cosB, sinB);
            batch.FillConvexPolygon(quad, outline);
        }

        if (!hasOutline || !flatFill || outline != fill)
        {
            FillQuadSpan(quad, c, hw, hh, cosL, sinL, bonePivot, in bone, origin, sx, sy, cosB, sinB);
            FillBodyPolygon(batch, in s, quad, fill, flatFill);
        }
    }

    private static void FillQuadSpan(
        Span<Vector2> quad,
        Vector2 c,
        float hw,
        float hh,
        float cosL,
        float sinL,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB)
    {
        quad[0] = RigSpace.Transform(RotateOffset(c, -hw, -hh, cosL, sinL), bonePivot, in bone, origin, sx, sy, cosB, sinB);
        quad[1] = RigSpace.Transform(RotateOffset(c, hw, -hh, cosL, sinL), bonePivot, in bone, origin, sx, sy, cosB, sinB);
        quad[2] = RigSpace.Transform(RotateOffset(c, hw, hh, cosL, sinL), bonePivot, in bone, origin, sx, sy, cosB, sinB);
        quad[3] = RigSpace.Transform(RotateOffset(c, -hw, hh, cosL, sinL), bonePivot, in bone, origin, sx, sy, cosB, sinB);
    }

    private static void DrawPolygon(
        GeometryBatch batch,
        in CompiledVectorShape s,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB,
        ColorRgba fill,
        bool hasOutline,
        ColorRgba outline,
        bool flatFill)
    {
        Vector2[]? rawPts = s.PolygonPoints;
        if (rawPts is null || rawPts.Length < 3)
        {
            return;
        }

        Span<Vector2> pts = stackalloc Vector2[rawPts.Length];
        for (int i = 0; i < rawPts.Length; i++)
        {
            pts[i] = RigSpace.Transform(rawPts[i], bonePivot, in bone, origin, sx, sy, cosB, sinB);
        }

        FillBodyPolygon(batch, in s, pts, fill, flatFill);
        if (hasOutline)
        {
            float stroke = MathF.Max(1f, s.OutlineThickness * MathF.Abs(sx));
            for (int i = 0; i < pts.Length; i++)
            {
                batch.DrawLine(pts[i], pts[(i + 1) % pts.Length], outline, stroke);
            }
        }
    }

    private static Vector2 RotateOffset(Vector2 c, float dx, float dy, float cos, float sin) =>
        new(c.X + (dx * cos) - (dy * sin), c.Y + (dx * sin) + (dy * cos));

    internal static Vector2[] BuildUnitCircle(int count)
    {
        Vector2[] arr = new Vector2[count];
        float step = MathF.Tau / count;
        for (int i = 0; i < count; i++)
        {
            float a = i * step;
            arr[i] = new Vector2(MathF.Cos(a), MathF.Sin(a));
        }

        return arr;
    }
}
