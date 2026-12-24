// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Caps, helmets, crowns and hoods on the Headgear bone.
/// </summary>
internal static class HeadArmorPainter
{
    /// <summary>Gets whether this headgear covers the whole head, so neither face nor hair is drawn.</summary>
    internal static bool HidesFaceAndHair(ushort headId) => WornArmorModels.IsIronHelmet(headId);

    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headgearPose,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isNorth,
        ushort headId,
        IVectorArtLibrary? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f)
    {
        if (headId == 0)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Headgear);
        float absS = MathF.Abs(sx);
        Span<Vector2> poly = stackalloc Vector2[4];
        ColorRgba outlineCol = ArmorFinish.PieceOutline(forgeLevel, glow, fxTime, hitFlash);

        if (WornArmorModels.IsLeatherCap(headId))
        {
            (ColorRgba capMain, ColorRgba plumeTrim) = ArmorFinish.ResolveColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(180, 83, 9, 255),
                defaultTrim: new ColorRgba(250, 204, 21, 255),
                forgeLevel);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.6f, -28.6f), (7.6f, -28.6f), (2.2f, -37.2f), (-4.0f, -35.8f));
            RigSpace.DrawOutlinedPoly(batch, poly, capMain, outlineCol, 1.1f * absS, hitFlash);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (2.6f, -32.6f), (7.8f, -37.8f), (8.4f, -35.2f), (4.0f, -31.2f));
            RigSpace.DrawOutlinedPoly(batch, poly, plumeTrim, outlineCol, 0.8f * absS, hitFlash);
        }
        else if (WornArmorModels.IsIronHelmet(headId))
        {
            (ColorRgba helmMain, ColorRgba crestTrim) = ArmorFinish.ResolveColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(203, 213, 225, 255),
                defaultTrim: new ColorRgba(220, 38, 38, 255),
                forgeLevel);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.5f, -28.2f), (7.5f, -28.2f), (6.4f, -34.8f), (-6.4f, -34.8f));
            RigSpace.DrawOutlinedPoly(batch, poly, helmMain, outlineCol, 1.2f * absS, hitFlash);
            if (isNorth)
            {
                RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-6.8f, -28.4f), (6.8f, -28.4f), (6.2f, -23.0f), (-6.2f, -23.0f));
                RigSpace.DrawOutlinedPoly(batch, poly, new ColorRgba(148, 163, 184, 255), outlineCol, 1.0f * absS, hitFlash);
            }
            else
            {
                RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-4.8f, -28.2f), (4.8f, -28.2f), (4.8f, -26.4f), (-4.8f, -26.4f));
                batch.FillConvexPolygon(poly, outlineCol);
                RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-3.4f, -27.7f), (3.4f, -27.7f), (3.4f, -26.9f), (-3.4f, -26.9f));
                batch.FillConvexPolygon(poly, HitFlash.Apply(new ColorRgba(125, 211, 252, 255), hitFlash));
            }

            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-2.0f, -34.4f), (2.2f, -34.4f), (0.6f, -39.6f), (-2.4f, -37.6f));
            RigSpace.DrawOutlinedPoly(batch, poly, crestTrim, outlineCol, 0.9f * absS, hitFlash);

            if (isSouth)
            {
                Span<Vector2> wing = stackalloc Vector2[3];
                RigSpace.FillTri(wing, pivot, headgearPose, origin, sx, sy, (-8.8f, -29.6f), (-6.4f, -32.2f), (-6.8f, -27.8f));
                RigSpace.DrawOutlinedPoly(batch, wing, new ColorRgba(250, 204, 21, 255), outlineCol, 0.8f * absS, hitFlash);
                RigSpace.FillTri(wing, pivot, headgearPose, origin, sx, sy, (8.8f, -29.6f), (6.8f, -27.8f), (6.4f, -32.2f));
                RigSpace.DrawOutlinedPoly(batch, wing, new ColorRgba(250, 204, 21, 255), outlineCol, 0.8f * absS, hitFlash);
            }
        }
        else if (WornArmorModels.IsCrystalCrown(headId))
        {
            (ColorRgba crownBand, ColorRgba crystalMain) = ArmorFinish.ResolveColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(250, 204, 21, 255),
                defaultTrim: new ColorRgba(34, 211, 238, 255),
                forgeLevel);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-6.8f, -29.6f), (6.8f, -29.6f), (6.6f, -31.8f), (-6.6f, -31.8f));
            RigSpace.DrawOutlinedPoly(batch, poly, crownBand, outlineCol, 0.9f * absS, hitFlash);

            Span<Vector2> spire = stackalloc Vector2[3];
            RigSpace.FillTri(spire, pivot, headgearPose, origin, sx, sy, (-2.4f, -31.6f), (0.0f, -38.8f), (2.4f, -31.6f));
            RigSpace.DrawOutlinedPoly(batch, spire, crystalMain, outlineCol, 0.9f * absS, hitFlash);
            Vector2 gem = RigSpace.Transform(new Vector2(0f, -34.2f), pivot, headgearPose, origin, sx, sy);
            batch.FillCircle(gem, 1.5f * absS, HitFlash.Apply(new ColorRgba(207, 250, 254, 255), hitFlash), 8);
        }
        else
        {
            (ColorRgba hoodMain, ColorRgba hoodTrim) = ArmorFinish.ResolveColors(
                headId,
                art,
                defaultPrimary: new ColorRgba(71, 85, 105, 255),
                defaultTrim: new ColorRgba(203, 213, 225, 255),
                forgeLevel);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.2f, -28.6f), (7.2f, -28.6f), (5.2f, -35.6f), (-5.2f, -35.6f));
            RigSpace.DrawOutlinedPoly(batch, poly, hoodMain, outlineCol, 1.0f * absS, hitFlash);
            RigSpace.FillQuad(poly, pivot, headgearPose, origin, sx, sy, (-7.4f, -28.6f), (7.4f, -28.6f), (7.0f, -30.2f), (-7.0f, -30.2f));
            RigSpace.DrawOutlinedPoly(batch, poly, hoodTrim, outlineCol, 0.8f * absS, hitFlash);
        }
    }
}
