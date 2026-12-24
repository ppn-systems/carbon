// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// The tool or weapon in the front hand, with its forge sheen, enchant aura, bow string and staff focus.
/// </summary>
internal static class HeldItemRenderer
{
    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        CompiledItemVectorArt item,
        Vector2 footPos,
        Direction8 dir8,
        float uniformScale,
        bool mirrorX,
        in BonePose frontArmPose,
        in ActionState action,
        float swingTimer,
        byte weaponUpgradeLevel = 0,
        float stretchX = 1f,
        float stretchY = 1f,
        byte weaponEnchantLines = 0,
        float fxTime = 0f,
        bool reduceFlashes = false)
    {
        if (!item.IsHeldVisible && !action.IsActive)
        {
            return;
        }

        HeldItemPose held = EquippedItemPose.Compute(rig, item, footPos, dir8, uniformScale, mirrorX, in frontArmPose, in action, swingTimer, stretchX, stretchY);
        float totalRot = held.Rotation;
        float itemScale = held.Scale;
        Vector2 itemCenter = held.Center;
        // Prompt #19: the forge sheen recolours the weapon itself; the enchant aura (line count and category packed by the
        // server, EnchantGlow) outlines it and sends rune motes around it.
        (float px, GraphicsQuality fx) = EffectDetail.For(batch, itemScale * 0.75f);
        EnchantGlow glow = EnchantGlow.Unpack(weaponEnchantLines);
        Vector2 orbit = new(10f * itemScale, 6f * itemScale);
        EnchantAura.DrawBehind(batch, item, itemCenter, itemScale, totalRot, glow, px, orbit, fxTime, fx);
        ForgeSheen.Draw(batch, item, itemCenter, itemScale, totalRot, weaponUpgradeLevel, px, fxTime, reduceFlashes ? GraphicsQuality.Low : fx, hasAura: glow.Lines > 0);
        EnchantAura.DrawInFront(batch, itemCenter, glow, px, orbit, fxTime, fx);

        if (EquippedItemPose.TryBowString(in action, in held, out BowStringPose bow))
        {
            batch.DrawLine(bow.TopLimb, bow.Nock, new ColorRgba(248, 250, 252, 235), 1.3f * itemScale);
            batch.DrawLine(bow.BottomLimb, bow.Nock, new ColorRgba(248, 250, 252, 235), 1.3f * itemScale);
            batch.DrawLine(bow.Nock, bow.ArrowTip, new ColorRgba(253, 224, 71, 240), 1.6f * itemScale);
            batch.FillCircle(bow.ArrowTip, 1.8f * itemScale, item.AccentColor, 8);
        }
        else if (EquippedItemPose.TryStaffFocus(in action, in held, out StaffFocusPose staff))
        {
            batch.DrawCircle(staff.Focus, staff.RingRadius, new ColorRgba(item.AccentColor.R, item.AccentColor.G, item.AccentColor.B, staff.Alpha), 16, 1.4f * itemScale);
            batch.FillCircle(staff.Focus, staff.CoreRadius, new ColorRgba(224, 242, 254, staff.Alpha), 10);
        }
    }
}
