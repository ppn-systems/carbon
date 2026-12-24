// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Pure canvas-space layout rectangles for <see cref="ClassSkillsModalWidget"/>.
/// </summary>
internal static class ClassSkillsLayout
{
    public const int MaxRenderedCards = 10;
    public const int Columns = 2;

    public static RectangleF GetTabRect(in PlayerModalLayout layout, int tabIndex)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float gap = MathF.Round(8f * s);
        float tabW = MathF.Round(132f * s);
        float tabH = MathF.Round(22f * s);
        return new RectangleF(
            layout.ContentX + pad + (tabIndex * (tabW + gap)),
            layout.ContentY + MathF.Round(6f * s),
            tabW,
            tabH);
    }

    public static RectangleF GetCardRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float gap = MathF.Round(8f * s);
        float cardW = (layout.ContentW - (pad * 2f) - gap) * 0.5f;
        float cardH = MathF.Round(66f * s);
        float rowGap = MathF.Round(4f * s);
        float topOffset = MathF.Round(34f * s);
        int col = index % Columns;
        int row = index / Columns;
        return new RectangleF(
            layout.ContentX + pad + (col * (cardW + gap)),
            layout.ContentY + topOffset + (row * (cardH + rowGap)),
            cardW,
            cardH);
    }

    /// <summary>The socket of a card's skill icon, centred on the card's left column.</summary>
    public static RectangleF GetIconSocketRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF card = GetCardRect(in layout, index);
        float size = SkillGlyphRenderer.SlotPixels(38f, s);
        return new RectangleF(
            card.X + MathF.Max(2f, MathF.Round((27f * s) - (size * 0.5f))),
            card.Y + MathF.Round((31f * s) - (size * 0.5f)),
            size,
            size);
    }

    public static RectangleF GetUpgradeButtonRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF card = GetCardRect(in layout, index);
        float btnW = MathF.Round(78f * s);
        float btnH = MathF.Round(26f * s);
        return new RectangleF(card.Right - btnW - MathF.Round(8f * s), card.Y + MathF.Round(30f * s), btnW, btnH);
    }

    /// <summary>The Skill Master's train button: on the card's last row, under the full-width name and summary.</summary>
    public static RectangleF GetTrainButtonRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF card = GetCardRect(in layout, index);
        float btnW = MathF.Round(70f * s);
        float btnH = MathF.Round(22f * s);
        return new RectangleF(card.Right - btnW - MathF.Round(6f * s), card.Bottom - btnH - MathF.Round(4f * s), btnW, btnH);
    }

    public static RectangleF GetBarStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float pad = MathF.Round(10f * s);
        float stripH = MathF.Round(56f * s);
        return new RectangleF(
            layout.ContentX + pad,
            layout.ContentY + layout.ContentH - stripH - pad,
            layout.ContentW - (pad * 2f),
            stripH);
    }

    public static RectangleF GetBarSlotRect(in PlayerModalLayout layout, int slotIndex)
    {
        float s = layout.Scale;
        RectangleF strip = GetBarStripRect(in layout);
        float slotSize = SkillGlyphRenderer.SlotPixels(30f, s);
        float gap = MathF.Round(4f * s);
        float startX = strip.Right - MathF.Round(10f * s) - ((HudBarLayout.SkillBarSlotCount * slotSize) + ((HudBarLayout.SkillBarSlotCount - 1) * gap));
        return new RectangleF(startX + (slotIndex * (slotSize + gap)), strip.Y + MathF.Round((strip.Height - slotSize) * 0.5f), slotSize, slotSize);
    }
}
