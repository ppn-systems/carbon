// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Leg plates and boots on the leg bones.
/// </summary>
internal static class LegArmorPainter
{
    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isNorth,
        bool isSide,
        VisualEquipmentLoadout eq,
        IVectorArtLibrary? art,
        float hitFlash,
        float fxTime = 0f)
    {
        if (eq.LegsId != 0)
        {
            (ColorRgba legMain, ColorRgba kneePlate) = ArmorFinish.ResolveColors(
                eq.LegsId,
                art,
                defaultPrimary: new ColorRgba(146, 64, 14, 255),
                defaultTrim: new ColorRgba(217, 119, 6, 255),
                eq.ArmorFx.LegsLevel);
            ColorRgba legOutline = ArmorFinish.PieceOutline(eq.ArmorFx.LegsLevel, eq.ArmorFx.LegsGlow, fxTime, hitFlash);

            if (isSide)
            {
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, -1.6f, legMain, kneePlate, legOutline, hitFlash);
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, 2.0f, legMain, kneePlate, legOutline, hitFlash);
            }
            else
            {
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, -3.2f, legMain, kneePlate, legOutline, hitFlash);
                DrawLegPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, 3.2f, legMain, kneePlate, legOutline, hitFlash);
            }
        }

        if (eq.FeetId != 0)
        {
            (ColorRgba bootCol, ColorRgba trimCol) = ArmorFinish.ResolveColors(
                eq.FeetId,
                art,
                defaultPrimary: new ColorRgba(180, 83, 9, 255),
                defaultTrim: new ColorRgba(250, 204, 21, 255),
                eq.ArmorFx.FeetLevel);
            ColorRgba bootOutline = ArmorFinish.PieceOutline(eq.ArmorFx.FeetLevel, eq.ArmorFx.FeetGlow, fxTime, hitFlash);

            float lx = isSide ? -1.8f : -3.4f;
            float rx = isSide ? 2.6f : 3.4f;
            DrawBootPlate(batch, rig.GetBonePivot(VectorBoneId.LegLeft), bones[(int)VectorBoneId.LegLeft], origin, sx, sy, lx, bootCol, trimCol, bootOutline, isNorth, hitFlash);
            DrawBootPlate(batch, rig.GetBonePivot(VectorBoneId.LegRight), bones[(int)VectorBoneId.LegRight], origin, sx, sy, rx, bootCol, trimCol, bootOutline, isNorth, hitFlash);
        }
    }

    private static void DrawLegPlate(
        GeometryBatch batch,
        Vector2 pivot,
        in BonePose pose,
        Vector2 origin,
        float sx,
        float sy,
        float legX,
        ColorRgba main,
        ColorRgba knee,
        ColorRgba outline,
        float hitFlash)
    {
        float absS = MathF.Abs(sx);
        Span<Vector2> poly = stackalloc Vector2[4];
        RigSpace.FillQuad(poly, pivot, pose, origin, sx, sy, (legX - 2.0f, -9.8f), (legX + 2.0f, -9.8f), (legX + 2.1f, -3.8f), (legX - 2.1f, -3.8f));
        RigSpace.DrawOutlinedPoly(batch, poly, main, outline, 0.9f * absS, hitFlash);
        Vector2 kp = RigSpace.Transform(new Vector2(legX, -5.8f), pivot, pose, origin, sx, sy);
        batch.FillCircle(kp, 1.6f * absS, HitFlash.Apply(knee, hitFlash), 8);
    }

    private static void DrawBootPlate(
        GeometryBatch batch,
        Vector2 pivot,
        in BonePose pose,
        Vector2 origin,
        float sx,
        float sy,
        float legX,
        ColorRgba bootCol,
        ColorRgba trimCol,
        ColorRgba outline,
        bool isNorth,
        float hitFlash)
    {
        float absS = MathF.Abs(sx);
        Vector2 footPos = RigSpace.Transform(new Vector2(legX, -1.2f), pivot, pose, origin, sx, sy);
        batch.FillCircle(footPos, 2.5f * absS, outline, 10);
        batch.FillCircle(footPos, 1.9f * absS, HitFlash.Apply(bootCol, hitFlash), 10);
        if (!isNorth)
        {
            Vector2 cuffPos = RigSpace.Transform(new Vector2(legX, -3.5f), pivot, pose, origin, sx, sy);
            batch.FillCircle(cuffPos, 1.5f * absS, HitFlash.Apply(trimCol, hitFlash), 8);
        }
    }
}
