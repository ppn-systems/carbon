// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The cape a chest piece wears on the Cape bone: two panels, the lower one swinging further than the upper.
/// </summary>
internal static class CapeRenderer
{
    /// <summary>How much further the lower panel swings than the spring turns the whole cape.</summary>
    internal const float LowerSwing = 1.7f;

    private const float JointY = -13f;

    private static readonly ColorRgba s_base = new(0xA6, 0x1E, 0x2B, 255);
    private static readonly ColorRgba s_shade = new(0x6E, 0x12, 0x20, 255);
    private static readonly ColorRgba s_light = new(0xC9, 0x38, 0x44, 255);
    private static readonly ColorRgba s_clasp = new(0xE0, 0xB8, 0x4A, 255);

    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose capePose,
        float springRadians,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        ushort chestId,
        IVectorArtLibrary? art,
        float hitFlash)
    {
        if (chestId == 0)
        {
            return;
        }

        (ColorRgba main, ColorRgba light, ColorRgba shade) = Colours(chestId, art);
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Cape);
        bool profile = view == RigView.Side;
        bool shaded = EffectDetail.For(batch, 1f).Quality != GraphicsQuality.Low;
        float extra = springRadians * (LowerSwing - 1f);
        ColorRgba ink = HitFlash.Apply(RigSpace.Outline, hitFlash * 0.45f);

        // Profile capes trail behind the back; from the front and the back they spread from both shoulders.
        float wide = view == RigView.Back ? 1.1f : 1f;
        Span<Vector2> upper = stackalloc Vector2[4];
        Span<Vector2> lower = stackalloc Vector2[5];
        upper[0] = profile ? new Vector2(-5.6f, -21.4f) : new Vector2(-6.6f * wide, -21.4f);
        upper[1] = profile ? new Vector2(1.6f, -21.4f) : new Vector2(6.6f * wide, -21.4f);
        upper[2] = profile ? new Vector2(-1.4f, JointY) : new Vector2(7.8f * wide, JointY);
        upper[3] = profile ? new Vector2(-8.6f, JointY) : new Vector2(-7.8f * wide, JointY);
        lower[0] = upper[3];
        lower[1] = upper[2];
        lower[2] = profile ? new Vector2(-3.2f, -4.6f) : new Vector2(9f * wide, -4.6f);
        lower[3] = profile ? new Vector2(-7.4f, -2.8f) : new Vector2(0f, -3f);
        lower[4] = profile ? new Vector2(-11.2f, -5f) : new Vector2(-9f * wide, -4.6f);
        Swing(lower, extra);

        ToScreen(upper, pivot, in capePose, origin, sx, sy);
        ToScreen(lower, pivot, in capePose, origin, sx, sy);
        Outline(batch, upper, ink, 2.2f * MathF.Abs(sx));
        Outline(batch, lower, ink, 2.2f * MathF.Abs(sx));
        ColorRgba fill = HitFlash.Apply(view == RigView.Back ? main : shade, hitFlash);
        batch.FillConvexPolygon(upper, fill);
        batch.FillConvexPolygon(lower, fill);

        if (shaded)
        {
            // Two folds, lit on the left one and shaded on the right.
            float left = profile ? -6.2f : -4.2f;
            float right = profile ? -3.4f : 3.2f;
            Fold(batch, pivot, in capePose, origin, sx, sy, left, extra, HitFlash.Apply(view == RigView.Back ? light : main, hitFlash));
            Fold(batch, pivot, in capePose, origin, sx, sy, right, extra, HitFlash.Apply(view == RigView.Back ? shade : main, hitFlash));
        }

        Span<Vector2> clasp =
        [
            upper[0],
            upper[1],
            Vector2.Lerp(upper[1], upper[2], 0.16f),
            Vector2.Lerp(upper[0], upper[3], 0.16f),
        ];
        batch.FillConvexPolygon(clasp, HitFlash.Apply(s_clasp, hitFlash));
    }

    /// <summary>Gets the cape colours: the item's cape colour, or the plain red when its art gives none.</summary>
    internal static (ColorRgba Main, ColorRgba Light, ColorRgba Shade) Colours(ushort chestId, IVectorArtLibrary? art)
    {
        if (art is null || !art.TryGetItem(chestId, out CompiledItemVectorArt? item) || item.ArmorCapeColor.A == 0)
        {
            return (s_base, s_light, s_shade);
        }

        (ColorRgba top, ColorRgba bottom) = ShadeRamp.For(item.ArmorCapeColor);
        return (item.ArmorCapeColor, top, bottom);
    }

    private static void Swing(Span<Vector2> points, float radians)
    {
        (float sin, float cos) = MathF.SinCos(radians);
        Vector2 joint = new(0f, JointY);
        for (int i = 2; i < points.Length; i++)
        {
            Vector2 d = points[i] - joint;
            points[i] = joint + new Vector2((d.X * cos) - (d.Y * sin), (d.X * sin) + (d.Y * cos));
        }
    }

    private static void Fold(GeometryBatch batch, Vector2 pivot, in BonePose pose, Vector2 origin, float sx, float sy, float x, float extra, ColorRgba colour)
    {
        Span<Vector2> strip =
        [
            new Vector2(x - 0.7f, -18f),
            new Vector2(x + 0.7f, -18f),
            new Vector2((x * 1.3f) + 0.9f, -4.6f),
            new Vector2((x * 1.3f) - 0.9f, -4.6f),
        ];
        Swing(strip, extra);
        ToScreen(strip, pivot, in pose, origin, sx, sy);
        batch.FillConvexPolygon(strip, colour);
    }

    private static void ToScreen(Span<Vector2> points, Vector2 pivot, in BonePose pose, Vector2 origin, float sx, float sy)
    {
        ShapePlacement at = new(pivot, in pose, origin, sx, sy);
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = at.Place(points[i]);
        }
    }

    private static void Outline(GeometryBatch batch, ReadOnlySpan<Vector2> points, ColorRgba ink, float width)
    {
        for (int i = 0; i < points.Length; i++)
        {
            batch.DrawLine(points[i], points[(i + 1) % points.Length], ink, width);
        }
    }
}
