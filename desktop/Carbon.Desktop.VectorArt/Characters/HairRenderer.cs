// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The hairstyles of a modular character.
/// </summary>
internal static class HairRenderer
{
    /// <summary>Draws the hair over the Head bone: the back of the head facing north, the fringe otherwise.</summary>
    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headPose,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isSide,
        bool isNorth,
        in CharacterPalette palette,
        float hitFlash)
    {
        Vector2 headPivot = rig.GetBonePivot(VectorBoneId.Head);
        float absS = MathF.Abs(sx);
        int hairStyle = palette.HairPart;
        ColorRgba hairMain = palette.Hair;
        ColorRgba hairHi = palette.HairHighlight;
        ColorRgba outlineCol = HitFlash.Apply(RigSpace.Outline, hitFlash * 0.45f);

        Span<Vector2> poly = stackalloc Vector2[4];
        if (isNorth)
        {
            Vector2 domeCenter = RigSpace.Transform(new Vector2(0f, -26.8f), headPivot, headPose, origin, sx, sy);
            batch.FillCircle(domeCenter, 6.9f * absS, outlineCol, 14);
            batch.FillCircle(domeCenter, 6.0f * absS, HitFlash.Apply(hairMain, hitFlash), 14);

            if (hairStyle == 1)
            {
                Span<Vector2> tri = stackalloc Vector2[3];
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (-6.2f, -29.2f), (-2.8f, -35.6f), (0.2f, -29.8f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.85f * absS, hitFlash);
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (-2.0f, -29.8f), (0.6f, -36.4f), (3.4f, -29.4f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairHi, outlineCol, 0.85f * absS, hitFlash);
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (2.0f, -29.4f), (5.6f, -34.6f), (6.2f, -28.8f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.85f * absS, hitFlash);
            }
            else if (hairStyle == 2)
            {
                RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.4f, -26.5f), (6.4f, -26.5f), (5.2f, -18.2f), (-5.2f, -18.2f));
                RigSpace.DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.9f * absS, hitFlash);
            }
            else
            {
                RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-5.4f, -25.8f), (5.4f, -25.8f), (4.2f, -21.2f), (-4.2f, -21.2f));
                RigSpace.DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.85f * absS, hitFlash);
            }
        }

        if (isSouth || isSide)
        {
            if (hairStyle == 1)
            {
                Span<Vector2> tri = stackalloc Vector2[3];
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (-6.8f, -29.0f), (-3.2f, -35.8f), (0.0f, -29.4f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.9f * absS, hitFlash);
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (-2.2f, -29.4f), (0.5f, -36.5f), (3.4f, -29.2f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairHi, outlineCol, 0.9f * absS, hitFlash);
                RigSpace.FillTri(tri, headPivot, headPose, origin, sx, sy, (1.8f, -29.2f), (5.8f, -34.8f), (6.8f, -28.8f));
                RigSpace.DrawOutlinedPoly(batch, tri, hairMain, outlineCol, 0.9f * absS, hitFlash);
            }
            else if (hairStyle == 2)
            {
                RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.8f, -29.0f), (6.8f, -29.0f), (5.4f, -33.2f), (-5.4f, -33.2f));
                RigSpace.DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.9f * absS, hitFlash);
                if (isSouth)
                {
                    RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-7.2f, -28.8f), (-5.2f, -28.8f), (-5.6f, -19.5f), (-7.4f, -20.5f));
                    RigSpace.DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.8f * absS, hitFlash);
                    RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (5.2f, -28.8f), (7.2f, -28.8f), (7.4f, -20.5f), (5.6f, -19.5f));
                    RigSpace.DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.8f * absS, hitFlash);
                }
            }
            else if (hairStyle == 3)
            {
                RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.6f, -28.6f), (6.6f, -29.6f), (4.6f, -33.6f), (-5.2f, -32.6f));
                RigSpace.DrawOutlinedPoly(batch, poly, hairHi, outlineCol, 0.9f * absS, hitFlash);
            }
            else
            {
                RigSpace.FillQuad(poly, headPivot, headPose, origin, sx, sy, (-6.6f, -28.8f), (6.6f, -28.8f), (5.2f, -33.0f), (-5.2f, -33.0f));
                RigSpace.DrawOutlinedPoly(batch, poly, hairMain, outlineCol, 0.9f * absS, hitFlash);
            }
        }
    }
}
