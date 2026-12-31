// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// Caps, helmets, crowns and hoods on the Headgear bone.
/// </summary>
internal static class HeadArmorPainter
{
    /// <summary>Gets whether this headgear covers the whole head, so neither face nor hair is drawn.</summary>
    internal static bool HidesFaceAndHair(ArmourStyle style) => style == ArmourStyle.Greathelm;

    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose headgearPose,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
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

        PartColours colours = ArmorFinish.Colours(
            headId,
            art,
            ArmorFinish.HeadValue,
            new ColorRgba(71, 85, 105, 255),
            new ColorRgba(203, 213, 225, 255),
            forgeLevel);
        PartPainter painter = new(batch, rig.GetBonePivot(VectorBoneId.Headgear), in headgearPose, origin, sx, sy, hitFlash)
        {
            Aura = ArmorFinish.AuraLight(glow, fxTime),
        };
        painter.Draw(HeadArmorModels.Of(ArmorFinish.StyleOf(headId, art), view), colours);
    }
}
