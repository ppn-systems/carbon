// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Desktop.VectorArt.Items;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Draws the slot part of the forge treatment the same way in every widget (prompt #19): a thin corner frame in the band
/// colour and the corner <c>+N</c> badge. The item icon itself carries the forge sheen (<c>ForgeSheen</c>); the slot's
/// own border stays the rarity colour.
/// </summary>
internal static class EnhancementSlotOverlay
{
    /// <summary>
    /// Draws the corner frame and the badge plate (geometry pass, over the slot frame). Corner arms grow with the band; +10
    /// also gets a faint full frame. <paramref name="scale"/> is the UI scale.
    /// </summary>
    public static void DrawFrame(GeometryBatch batch, in RectangleF rect, byte level, float scale, bool atFoot = false)
    {
        if (level == 0)
        {
            return;
        }

        ref readonly EnhancementTierStyle style = ref EnhancementTierStyles.Get(level);
        float px = MathF.Max(1f, MathF.Round(scale));
        float inset = MathF.Round(2f * scale);
        float arm = MathF.Round((4f + style.Tier) * scale);
        float l = MathF.Floor(rect.X + inset);
        float t = MathF.Floor(rect.Y + inset);
        float r = MathF.Floor(rect.Right - inset - px);
        float b = MathF.Floor(rect.Bottom - inset - px);
        if (style.Tier >= 5)
        {
            batch.DrawRectangle(new RectangleF(l, t, r - l + px, b - t + px), style.Accent.WithAlphaFactor(0.35f), px);
        }

        ColorRgba c = style.Accent.WithAlphaFactor(0.9f);
        batch.FillRectangle(new RectangleF(l, t, arm, px), c);
        batch.FillRectangle(new RectangleF(l, t, px, arm), c);
        batch.FillRectangle(new RectangleF(r - arm + px, t, arm, px), c);
        batch.FillRectangle(new RectangleF(r, t, px, arm), c);
        batch.FillRectangle(new RectangleF(l, b, arm, px), c);
        batch.FillRectangle(new RectangleF(l, b - arm + px, px, arm), c);
        batch.FillRectangle(new RectangleF(r - arm + px, b, arm, px), c);
        batch.FillRectangle(new RectangleF(r, b - arm + px, px, arm), c);

        RectangleF plate = GetBadgeRect(in rect, level, scale, atFoot);
        batch.FillRectangle(plate, new ColorRgba(8, 10, 14, 230));
        batch.DrawRectangle(plate, style.Accent, MathF.Max(1f, 1.2f * scale));
    }

    /// <summary>Draws the <c>+N</c> badge text on its plate (text pass).</summary>
    public static void DrawBadgeText(SpriteBatch spriteBatch, BitmapFont font, in RectangleF rect, byte level, float textScale, float scale, bool atFoot = false)
    {
        if (level == 0)
        {
            return;
        }

        string badge = EnhancementTierStyles.Badge(level);
        RectangleF plate = GetBadgeRect(in rect, level, scale, atFoot);
        TextMeasureOutcome size = font.MeasureString(badge, TextLayoutOptions.Default, textScale);
        spriteBatch.DrawOutlinedString(
            font,
            badge,
            new System.Numerics.Vector2(plate.X + MathF.Floor((plate.Width - size.Width) * 0.5f), plate.Y + MathF.Floor((plate.Height - size.Height) * 0.5f)),
            EnhancementTierStyles.Get(level).Accent,
            UiPalette.TextOutline,
            1,
            textScale);
    }

    /// <summary>Gets the corner plate behind the badge: top right, or bottom right above the foot's bars.</summary>
    public static RectangleF GetBadgeRect(in RectangleF rect, byte level, float scale, bool atFoot = false)
    {
        float h = MathF.Round(15f * scale);
        float w = MathF.Round((level >= 10 ? 27f : 21f) * scale);
        float pad = MathF.Round(3f * scale);
        return new RectangleF(rect.Right - w - pad, atFoot ? rect.Bottom - h - MathF.Round(8f * scale) : rect.Y + pad, w, h);
    }
}
