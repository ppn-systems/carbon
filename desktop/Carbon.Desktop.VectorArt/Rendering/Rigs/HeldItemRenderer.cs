// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Painting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>
/// The tool or weapon in the front hand, with its forge sheen, enchant aura, bow string and staff focus.
/// </summary>
internal static class HeldItemRenderer
{
    /// <summary>Draws the item in <paramref name="frontArm"/> and returns where its tip landed, or <see langword="null"/> when none is shown.</summary>
    internal static Vector2? Draw(GeometryBatch batch, in HeldInHand hand, in BonePose frontArm)
    {
        ActionState action = hand.Action;
        if (hand.Item is not { } item || (!item.IsHeldVisible && !action.IsActive))
        {
            return null;
        }

        item = item.InHand.Bent(hand.Bend);

        HeldItemPose held = EquippedItemPose.Compute(
            hand.Rig, item, hand.FootPosition, hand.Direction, hand.UniformScale, hand.MirrorX, in frontArm, in action, hand.SwingTimer,
            hand.RestWeight, hand.Stretch.X, hand.Stretch.Y, hand.TipAngle);
        float totalRot = held.Rotation;
        float itemScale = held.Scale;
        Vector2 itemCenter = held.Center;
        // Prompt #19: the forge sheen recolours the weapon itself; the enchant aura (line count and category packed by the
        // server, EnchantGlow) outlines it and sends rune motes around it.
        (float px, GraphicsQuality fx) = EffectDetail.For(batch, itemScale * 0.75f);
        EnchantGlow glow = EnchantGlow.Unpack(hand.Equipment.WeaponEnchantLines);
        Vector2 orbit = new(10f * itemScale, 6f * itemScale);
        EnchantAura.DrawBehind(batch, item, itemCenter, itemScale, totalRot, glow, px, orbit, hand.Time, fx);
        ForgeSheen.Draw(batch, item, itemCenter, itemScale, totalRot, hand.Equipment.WeaponUpgradeLevel, px, hand.Time, hand.ReduceFlashes ? GraphicsQuality.Low : fx, hasAura: glow.Lines > 0);
        EnchantAura.DrawInFront(batch, itemCenter, glow, px, orbit, hand.Time, fx);
        if (hand.Fist.A > 0)
        {
            float pixel = batch.MinLineThickness > 0f ? batch.MinLineThickness : 1.5f * hand.UniformScale;
            DrawFist(batch, held.Hand, pixel, hand.Fist);
        }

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

        return held.ToWorld(item.TipPoint);
    }

    // A round hand of four art pixels closed over the grip, inside one pixel of ink, lit from the upper left, with the crease
    // of the thumb across the side the grip leaves by.
    internal static void DrawFist(GeometryBatch batch, Vector2 hand, float pixel, ColorRgba skin)
    {
        float left = MathF.Round((hand.X / pixel) - 2f) * pixel;
        float top = MathF.Round((hand.Y / pixel) - 2f) * pixel;
        (ColorRgba lit, ColorRgba shade) = ShadeRamp.ForSkin(skin);
        batch.FillRectangle(new RectangleF(left - pixel, top, 6f * pixel, 4f * pixel), RigInk.Outline);
        batch.FillRectangle(new RectangleF(left, top - pixel, 4f * pixel, 6f * pixel), RigInk.Outline);
        batch.FillRectangle(new RectangleF(left, top + pixel, 4f * pixel, 2f * pixel), skin);
        batch.FillRectangle(new RectangleF(left + pixel, top, 2f * pixel, 4f * pixel), skin);
        batch.FillRectangle(new RectangleF(left + (3f * pixel), top + pixel, pixel, 2f * pixel), shade);
        batch.FillRectangle(new RectangleF(left + pixel, top + (3f * pixel), 2f * pixel, pixel), shade);
        batch.FillRectangle(new RectangleF(left + pixel, top + pixel, pixel, pixel), lit);
        batch.FillRectangle(new RectangleF(left + (2f * pixel), top + (2f * pixel), 2f * pixel, pixel), RigInk.Outline);
    }
}
