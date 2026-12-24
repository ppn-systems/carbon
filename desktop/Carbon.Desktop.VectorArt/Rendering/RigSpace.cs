// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// Bone-space geometry shared by the painters of a posed rig.
/// </summary>
internal static class RigSpace
{
    /// <summary>The dark ink that outlines hair, faces and worn armour.</summary>
    internal static readonly ColorRgba Outline = new(20, 24, 36, 255);

    /// <summary>Places a design-space point on its posed bone, on screen.</summary>
    internal static Vector2 Transform(Vector2 local, Vector2 bonePivot, in BonePose bone, Vector2 origin, float sx, float sy) =>
        Transform(local, bonePivot, in bone, origin, sx, sy, MathF.Cos(bone.RotRad), MathF.Sin(bone.RotRad));

    /// <summary>As the other overload, with the bone rotation's cosine and sine already computed.</summary>
    internal static Vector2 Transform(
        Vector2 local,
        Vector2 bonePivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        float cosB,
        float sinB)
    {
        float lx = (local.X - bonePivot.X) * bone.ScaleX;
        float ly = (local.Y - bonePivot.Y) * bone.ScaleY;
        float rx = bonePivot.X + (lx * cosB) - (ly * sinB) + bone.Dx;
        float ry = bonePivot.Y + (lx * sinB) + (ly * cosB) + bone.Dy;
        return origin + RigTilt.Rotate(new Vector2(rx * sx, ry * sy), bone.TiltRadians);
    }

    internal static void DrawOutlinedPoly(GeometryBatch batch, Span<Vector2> pts, ColorRgba fill, ColorRgba outline, float stroke, float hitFlash)
    {
        for (int i = 0; i < pts.Length; i++)
        {
            batch.DrawLine(pts[i], pts[(i + 1) % pts.Length], outline, stroke);
        }

        batch.FillConvexPolygon(pts, HitFlash.Apply(fill, hitFlash));
    }

    internal static void FillQuad(
        Span<Vector2> quad,
        Vector2 pivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        (float X, float Y) p0,
        (float X, float Y) p1,
        (float X, float Y) p2,
        (float X, float Y) p3)
    {
        quad[0] = Transform(new Vector2(p0.X, p0.Y), pivot, in bone, origin, sx, sy);
        quad[1] = Transform(new Vector2(p1.X, p1.Y), pivot, in bone, origin, sx, sy);
        quad[2] = Transform(new Vector2(p2.X, p2.Y), pivot, in bone, origin, sx, sy);
        quad[3] = Transform(new Vector2(p3.X, p3.Y), pivot, in bone, origin, sx, sy);
    }

    internal static void FillTri(
        Span<Vector2> tri,
        Vector2 pivot,
        in BonePose bone,
        Vector2 origin,
        float sx,
        float sy,
        (float X, float Y) p0,
        (float X, float Y) p1,
        (float X, float Y) p2)
    {
        tri[0] = Transform(new Vector2(p0.X, p0.Y), pivot, in bone, origin, sx, sy);
        tri[1] = Transform(new Vector2(p1.X, p1.Y), pivot, in bone, origin, sx, sy);
        tri[2] = Transform(new Vector2(p2.X, p2.Y), pivot, in bone, origin, sx, sy);
    }

    /// <summary>
    /// The stroke and detail of the enchant and forge effects: one low-resolution pixel is the batch's minimum stroke in
    /// pixel mode; without the pixel target (Low preset) the effects stay still and motes are skipped.
    /// </summary>
    internal static (float Pixel, GraphicsQuality Quality) EffectDetail(GeometryBatch batch, float fallbackPixel) =>
        batch.MinLineThickness > 0f
            ? (batch.MinLineThickness, GraphicsQuality.Medium)
            : (MathF.Max(0.5f, fallbackPixel), GraphicsQuality.Low);
}
