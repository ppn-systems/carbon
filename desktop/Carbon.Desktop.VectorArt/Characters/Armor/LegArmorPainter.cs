// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// Leg plates and boots on the leg bones.
/// </summary>
internal static class LegArmorPainter
{
    // Where the legs stand, from the front and in profile.
    private const float FrontLegX = 3.2f;
    private const float ProfileFarX = -1.6f;
    private const float ProfileNearX = 2.0f;

    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        VisualEquipmentLoadout eq,
        IVectorArtLibrary? art,
        float hitFlash,
        float fxTime = 0f)
    {
        if (eq.LegsId != 0)
        {
            PartColours colours = ArmorFinish.Colours(
                eq.LegsId,
                art,
                ArmorFinish.LegsValue,
                new ColorRgba(146, 64, 14, 255),
                new ColorRgba(217, 119, 6, 255),
                eq.ArmorFx.LegsLevel);
            DrawPair(batch, rig, in bones, origin, sx, sy, view, LegArmorModels.Leg(ArmorFinish.StyleOf(eq.LegsId, art)), colours, ArmorFinish.AuraLight(eq.ArmorFx.LegsGlow, fxTime), hitFlash);
        }

        if (eq.FeetId != 0)
        {
            PartColours colours = ArmorFinish.Colours(
                eq.FeetId,
                art,
                ArmorFinish.FeetValue,
                new ColorRgba(180, 83, 9, 255),
                new ColorRgba(250, 204, 21, 255),
                eq.ArmorFx.FeetLevel);
            DrawPair(batch, rig, in bones, origin, sx, sy, view, LegArmorModels.Foot(ArmorFinish.StyleOf(eq.FeetId, art), view), colours, ArmorFinish.AuraLight(eq.ArmorFx.FeetGlow, fxTime), hitFlash);
        }
    }

    private static void DrawPair(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        ReadOnlySpan<RigPart> parts,
        in PartColours colours,
        ColorRgba aura,
        float hitFlash)
    {
        bool profile = view == RigView.Side;
        PartPainter left = new(batch, rig.GetBonePivot(VectorBoneId.LegLeft), in bones[(int)VectorBoneId.LegLeft], origin, sx, sy, hitFlash)
        {
            Offset = new Vector2(profile ? ProfileFarX : -FrontLegX, 0f),
            ScaleX = profile ? 1f : -1f,
            Aura = aura,
        };
        left.Draw(parts, profile ? colours.FarSide() : colours);

        PartPainter right = new(batch, rig.GetBonePivot(VectorBoneId.LegRight), in bones[(int)VectorBoneId.LegRight], origin, sx, sy, hitFlash)
        {
            Offset = new Vector2(profile ? ProfileNearX : FrontLegX, 0f),
            Aura = aura,
        };
        right.Draw(parts, colours);
    }
}
