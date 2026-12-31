// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// The cape a chest piece wears on the Cape bone: two panels, the lower one swinging further than the upper, with folds
/// that widen as they fall and the light on the left edge. Its hem and trim are <see cref="CapeTrim"/>'s.
/// </summary>
internal static class CapeRenderer
{
    /// <summary>How much further the lower panel swings than the spring turns the whole cape.</summary>
    internal const float LowerSwing = 1.7f;

    private static readonly ColorRgba s_base = new(0xA6, 0x1E, 0x2B, 255);
    private static readonly ColorRgba s_shade = new(0x6E, 0x12, 0x20, 255);
    private static readonly ColorRgba s_light = new(0xC9, 0x38, 0x44, 255);
    private static readonly ColorRgba s_warm = new(0xFF, 0xD9, 0x9C, 255);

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
        ColorRgba ink = HitFlash.Apply(RigInk.Outline, hitFlash * 0.45f);

        // Profile capes trail behind the back; from the front and the back they spread from both shoulders.
        float wide = view == RigView.Back ? 1.1f : 1f;
        Span<Vector2> upper =
        [
            profile ? new Vector2(-5.6f, -21.4f) : new Vector2(-6.6f * wide, -21.4f),
            profile ? new Vector2(1.6f, -21.4f) : new Vector2(6.6f * wide, -21.4f),
            profile ? new Vector2(-1.4f, CapeSpace.JointY) : new Vector2(7.8f * wide, CapeSpace.JointY),
            profile ? new Vector2(-8.6f, CapeSpace.JointY) : new Vector2(-7.8f * wide, CapeSpace.JointY),
        ];
        ArmourStyle style = ArmorFinish.StyleOf(chestId, art);
        CapeHem hem = HemOf(style, profile, wide);
        CapeSpace space = new(pivot, in capePose, origin, sx, sy, extra);
        float pixel = (batch.MinLineThickness > 0f ? batch.MinLineThickness : 1.5f * MathF.Abs(sx)) / MathF.Max(0.01f, MathF.Abs(sx));
        ColorRgba fill = HitFlash.Apply(view == RigView.Back ? main : shade, hitFlash);

        DrawPanels(batch, in space, upper, in hem, style, fill, ink, 2.2f * MathF.Abs(sx), shaded ? pixel : 0f);

        if (shaded)
        {
            // Two folds, lit on the left one and shaded on the right, and the light down the edge that faces it.
            float left = profile ? -6.2f : -4.2f;
            float right = profile ? -3.4f : 3.2f;
            Fold(batch, in space, left, HitFlash.Apply(view == RigView.Back ? light : main, hitFlash));
            Fold(batch, in space, right, HitFlash.Apply(view == RigView.Back ? shade : main, hitFlash));
            LitEdge(batch, in space, upper, in hem, sx < 0f, HitFlash.Apply(Warm(view == RigView.Back ? light : main), hitFlash), pixel);
            CapeTrim.DrawOn(batch, in space, in hem, style, HitFlash.Apply(Warm(light), hitFlash), view == RigView.Back, pixel);
        }

        Span<Vector2> clasp =
        [
            upper[0],
            upper[1],
            Vector2.Lerp(upper[1], upper[2], 0.16f),
            Vector2.Lerp(upper[0], upper[3], 0.16f),
        ];
        space.Lay(clasp);
        batch.FillConvexPolygon(clasp, HitFlash.Apply(CapeTrim.Gold, hitFlash));
    }

    // The shoulders' panel and the one that hangs from it, whole or in two tails about a deep notch: all their ink, then
    // what hangs below the hem (none at low detail, where the art pixel is given as zero), then their cloth.
    private static void DrawPanels(
        GeometryBatch batch, in CapeSpace space, ReadOnlySpan<Vector2> upper, in CapeHem hem, ArmourStyle style,
        ColorRgba fill, ColorRgba ink, float width, float pixel)
    {
        Span<Vector2> shoulders = [upper[0], upper[1], upper[2], upper[3]];
        space.Lay(shoulders);
        CapeSpace.Outline(batch, shoulders, ink, width);
        if (CapeTrim.IsSplit(style))
        {
            Vector2 waist = Vector2.Lerp(upper[3], upper[2], 0.5f);
            Span<Vector2> one = [upper[3], waist, hem.Middle, hem.LeftTip, hem.Left];
            Span<Vector2> other = [waist, upper[2], hem.Right, hem.RightTip, hem.Middle];
            space.Hang(one);
            space.Hang(other);
            CapeSpace.Outline(batch, one, ink, width);
            CapeSpace.Outline(batch, other, ink, width);
            CapeTrim.DrawBelow(batch, in space, in hem, style, fill, ink, pixel);
            batch.FillConvexPolygon(one, fill);
            batch.FillConvexPolygon(other, fill);
        }
        else
        {
            Span<Vector2> lower = [upper[3], upper[2], hem.Right, hem.Middle, hem.Left];
            space.Hang(lower);
            CapeSpace.Outline(batch, lower, ink, width);
            CapeTrim.DrawBelow(batch, in space, in hem, style, fill, ink, pixel);
            batch.FillConvexPolygon(lower, fill);
        }

        batch.FillConvexPolygon(shoulders, fill);
    }

    // A whole cape ends in one curve. A cape in two tails opens from a notch low enough to leave cloth under the crest, its
    // tips far enough apart that their ink does not close the gap.
    private static CapeHem HemOf(ArmourStyle style, bool profile, float wide)
    {
        CapeHem hem = profile
            ? new CapeHem(new Vector2(-11.2f, -5f), new Vector2(-7.4f, -2.8f), new Vector2(-3.2f, -4.6f))
            : new CapeHem(new Vector2(-9f * wide, -4.6f), new Vector2(0f, -3f), new Vector2(9f * wide, -4.6f));
        if (!CapeTrim.IsSplit(style))
        {
            return hem;
        }

        return profile
            ? hem with { Middle = new Vector2(-7.2f, -7.8f), LeftTip = new Vector2(-9.4f, -2.6f), RightTip = new Vector2(-5f, -2.6f) }
            : hem with { Middle = new Vector2(0f, -8.2f), LeftTip = new Vector2(-4.2f * wide, -2.6f), RightTip = new Vector2(4.2f * wide, -2.6f) };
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

    // Narrow at the shoulders, three times as wide at the hem.
    private static void Fold(GeometryBatch batch, in CapeSpace space, float x, ColorRgba colour)
    {
        Span<Vector2> strip =
        [
            new Vector2(x - 0.6f, -18f),
            new Vector2(x + 0.6f, -18f),
            new Vector2((x * 1.3f) + 1.8f, -5.6f),
            new Vector2((x * 1.3f) - 1.8f, -5.6f),
        ];
        space.Hang(strip);
        batch.FillConvexPolygon(strip, colour);
    }

    // One art pixel inside the edge on the screen's left, where the light comes from; a mirrored cape's is its other edge.
    private static void LitEdge(
        GeometryBatch batch, in CapeSpace space, ReadOnlySpan<Vector2> upper, in CapeHem hem, bool mirrored, ColorRgba colour, float pixel)
    {
        Vector2 top = mirrored ? upper[1] : upper[0];
        Vector2 waist = mirrored ? upper[2] : upper[3];
        Vector2 foot = mirrored ? hem.Right : hem.Left;
        Vector2 inward = new(mirrored ? -pixel : pixel, 0f);
        Span<Vector2> above = [top, top + inward, waist + inward, waist];
        Span<Vector2> below = [waist, waist + inward, foot + inward - new Vector2(0f, pixel), foot - new Vector2(0f, pixel)];
        space.Lay(above);
        space.Hang(below);
        batch.FillConvexPolygon(above, colour);
        batch.FillConvexPolygon(below, colour);
    }

    private static ColorRgba Warm(ColorRgba colour) => new(
        (byte)((colour.R + colour.R + s_warm.R) / 3), (byte)((colour.G + colour.G + s_warm.G) / 3), (byte)((colour.B + colour.B + s_warm.B) / 3), colour.A);
}
