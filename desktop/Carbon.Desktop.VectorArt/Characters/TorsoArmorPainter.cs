// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The chest piece on the Body bone and its pauldrons on the arm bones.
/// </summary>
internal static class TorsoArmorPainter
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
        ushort chestId,
        IVectorArtLibrary? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f)
    {
        if (chestId == 0)
        {
            return;
        }

        ColorRgba bodyCol = new(146, 64, 14, 255);
        ColorRgba highCol = new(217, 119, 6, 255);
        ColorRgba trimCol = new(245, 158, 11, 255);
        ColorRgba gemCol = new(253, 224, 71, 255);

        if (art is not null && art.TryGetItem(chestId, out CompiledItemVectorArt? chestArt) && chestArt.ArmorPrimaryColor.A > 0)
        {
            bodyCol = chestArt.ArmorPrimaryColor;
            highCol = chestArt.ArmorSecondaryColor.A > 0 ? chestArt.ArmorSecondaryColor : chestArt.ArmorPrimaryColor;
            trimCol = chestArt.ArmorTrimColor.A > 0 ? chestArt.ArmorTrimColor : chestArt.AccentColor;
            gemCol = chestArt.AccentColor;
        }

        ItemArtTint forge = ArmorFinish.PieceTint(forgeLevel);
        bodyCol = forge.ApplyFill(bodyCol);
        highCol = forge.ApplyFill(highCol);
        trimCol = forge.ApplyFill(trimCol);

        Vector2 bodyPivot = rig.GetBonePivot(VectorBoneId.Body);
        ref readonly BonePose bodyPose = ref bones[(int)VectorBoneId.Body];
        bool isRobe = WornArmorModels.IsCrystalRobe(chestId);

        // Body-bone pieces follow the body's torso width (ADR-042 D11); arm pieces follow the arm bones.
        float tsx = sx * rig.TorsoWidthScale;
        Span<Vector2> plate = stackalloc Vector2[4];
        float bottomY = isRobe ? -7.2f : -10.8f;
        float bottomW = isRobe ? 6.6f : 5.5f;
        RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-6.7f, -21.3f), (6.7f, -21.3f), (bottomW, bottomY), (-bottomW, bottomY));
        ColorRgba outlineCol = ArmorFinish.PieceOutline(forgeLevel, glow, fxTime, hitFlash);
        RigSpace.DrawOutlinedPoly(batch, plate, bodyCol, outlineCol, 1.1f * MathF.Abs(tsx), hitFlash);

        if (!isNorth)
        {
            float absScale = MathF.Abs(tsx);
            if (isRobe)
            {
                // Arcane robe V-lapel & glowing diamond clasp
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-3.6f, -20.8f), (3.6f, -20.8f), (1.8f, -13.0f), (-1.8f, -13.0f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(highCol, hitFlash));
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.6f, -20.8f), (1.6f, -20.8f), (1.2f, -8.0f), (-1.2f, -8.0f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(trimCol, hitFlash));
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (0f, -19.2f), (1.9f, -17.3f), (0f, -15.4f), (-1.9f, -17.3f));
                RigSpace.DrawOutlinedPoly(batch, plate, gemCol, outlineCol, 0.9f * absScale, hitFlash);
            }
            else if (WornArmorModels.IsIronChestplate(chestId))
            {
                // Sculpted steel cuirass highlight + center ridge + riveted belt
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-4.8f, -20.4f), (4.8f, -20.4f), (3.2f, -13.4f), (-3.2f, -13.4f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(highCol, hitFlash));
                Vector2 ridgeTop = RigSpace.Transform(new Vector2(0f, -20.4f), bodyPivot, bodyPose, origin, tsx, sy);
                Vector2 ridgeBot = RigSpace.Transform(new Vector2(0f, -13.2f), bodyPivot, bodyPose, origin, tsx, sy);
                batch.DrawLine(ridgeTop, ridgeBot, HitFlash.Apply(outlineCol, hitFlash * 0.5f), 1.0f * absScale);
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.7f, -12.0f), (5.7f, -12.0f), (5.7f, -9.8f), (-5.7f, -9.8f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(new ColorRgba(51, 65, 85, 255), hitFlash));
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.5f, -12.3f), (1.5f, -12.3f), (1.5f, -9.5f), (-1.5f, -9.5f));
                RigSpace.DrawOutlinedPoly(batch, plate, trimCol, outlineCol, 0.9f * absScale, hitFlash);
            }
            else
            {
                // Tunic / leather brigandine chest panel + diagonal baldric strap + brass buckle
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-4.4f, -20.2f), (4.4f, -20.2f), (3.4f, -13.2f), (-3.4f, -13.2f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(highCol, hitFlash));
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.6f, -21.0f), (-3.0f, -21.0f), (5.2f, -11.4f), (2.6f, -11.4f));
                RigSpace.DrawOutlinedPoly(batch, plate, new ColorRgba(92, 46, 14, 255), outlineCol, 0.85f * absScale, hitFlash);
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-5.7f, -12.0f), (5.7f, -12.0f), (5.7f, -9.8f), (-5.7f, -9.8f));
                batch.FillConvexPolygon(plate, HitFlash.Apply(new ColorRgba(69, 26, 3, 255), hitFlash));
                RigSpace.FillQuad(plate, bodyPivot, bodyPose, origin, tsx, sy, (-1.3f, -12.2f), (1.3f, -12.2f), (1.3f, -9.6f), (-1.3f, -9.6f));
                RigSpace.DrawOutlinedPoly(batch, plate, trimCol, outlineCol, 0.85f * absScale, hitFlash);
            }
        }

        float absS = MathF.Abs(sx);
        Vector2 armFPivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        ref readonly BonePose armFPose = ref bones[(int)VectorBoneId.ArmFront];
        Vector2 pauldronPos = RigSpace.Transform(isSide ? new Vector2(2.2f, -19.5f) : armFPivot + new Vector2(0.2f, 0f), armFPivot, armFPose, origin, sx, sy);
        batch.FillCircle(pauldronPos, 3.2f * absS, outlineCol, 12);
        batch.FillCircle(pauldronPos, 2.4f * absS, HitFlash.Apply(trimCol, hitFlash), 12);

        if (!isSide)
        {
            Vector2 armBPivot = rig.GetBonePivot(VectorBoneId.ArmBack);
            ref readonly BonePose armBPose = ref bones[(int)VectorBoneId.ArmBack];
            Vector2 backPauldron = RigSpace.Transform(armBPivot + new Vector2(-0.2f, 0f), armBPivot, armBPose, origin, sx, sy);
            batch.FillCircle(backPauldron, 3.0f * absS, outlineCol, 12);
            batch.FillCircle(backPauldron, 2.2f * absS, HitFlash.Apply(highCol, hitFlash), 12);
        }
    }
}
