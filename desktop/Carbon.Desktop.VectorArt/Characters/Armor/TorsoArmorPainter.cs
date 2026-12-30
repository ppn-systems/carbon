// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// The chest piece on the Body bone and its sleeves or pauldrons on the arm bones.
/// </summary>
internal static class TorsoArmorPainter
{
    // A chest seen in profile is narrower than from the front.
    private const float ProfileWidth = 0.85f;

    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        ushort chestId,
        IVectorArtLibrary? art,
        float hitFlash,
        byte forgeLevel = 0,
        byte glow = 0,
        float fxTime = 0f,
        ArmLayer layer = default)
    {
        if (chestId == 0)
        {
            return;
        }

        PartColours colours = ArmorFinish.Colours(
            chestId,
            art,
            ArmorFinish.ChestValue,
            new ColorRgba(146, 64, 14, 255),
            new ColorRgba(245, 158, 11, 255),
            forgeLevel);
        ArmourStyle style = ArmorFinish.StyleOf(chestId, art);
        ColorRgba aura = ArmorFinish.AuraLight(glow, fxTime);

        // Body-bone pieces follow the body's torso width (ADR-042 D11); arm pieces follow the arm bones.
        PartPainter body = new(batch, rig.GetBonePivot(VectorBoneId.Body), in bones[(int)VectorBoneId.Body], origin, sx * rig.TorsoWidthScale, sy, hitFlash)
        {
            ScaleX = view == RigView.Side ? ProfileWidth : 1f,
            Aura = aura,
        };
        if (!layer.ArmsOnly)
        {
            body.Draw(TorsoArmorModels.Of(style, view), colours);
        }

        ReadOnlySpan<RigPart> shoulder = TorsoArmorModels.Shoulder(style);
        Vector2 frontPivot = rig.GetBonePivot(VectorBoneId.ArmFront);
        PartPainter front = new(batch, frontPivot, in bones[(int)VectorBoneId.ArmFront], origin, sx, sy, hitFlash)
        {
            Offset = view == RigView.Side ? RigPoser.ProfileNearShoulder : frontPivot,
            Aura = aura,
        };
        if (layer.Draws(VectorBoneId.ArmFront))
        {
            front.Draw(shoulder, colours);
        }

        if (view != RigView.Side && layer.Draws(VectorBoneId.ArmBack))
        {
            Vector2 backPivot = rig.GetBonePivot(VectorBoneId.ArmBack);
            PartPainter back = new(batch, backPivot, in bones[(int)VectorBoneId.ArmBack], origin, sx, sy, hitFlash)
            {
                Offset = backPivot,
                ScaleX = -1f,
                Aura = aura,
            };
            back.Draw(shoulder, colours);
        }
    }
}
