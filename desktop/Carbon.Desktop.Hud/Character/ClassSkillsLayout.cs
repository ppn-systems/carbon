// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// Where the parts of both skill windows stand: two tabs, a two-column grid of skill cards and the strip under it.
/// </summary>
internal static class ClassSkillsLayout
{
    public const int MaxRenderedCards = 10;
    public const int Columns = 2;

    private const float TabsWidth = 240f;
    private const float CardsTop = 36f;
    private const float CardHeight = 64f;
    private const float CardPitch = 68f;
    private const float StripHeight = 58f;
    private const float TextInset = 56f;

    public static RectangleF GetTabBounds(in PlayerModalLayout layout) =>
        new(layout.ContentX, layout.ContentY, Units(in layout, TabsWidth), Units(in layout, UiTabStrip.Height));

    public static RectangleF GetTabRect(in PlayerModalLayout layout, int tabIndex) =>
        UiTabStrip.TabRect(GetTabBounds(in layout), tabIndex, 2);

    public static RectangleF GetCardRect(in PlayerModalLayout layout, int index)
    {
        float gap = Units(in layout, UiMetrics.Space2);
        float width = MathF.Floor((layout.ContentW - gap) / Columns);
        return new RectangleF(
            layout.ContentX + (index % Columns * (width + gap)),
            layout.ContentY + Units(in layout, CardsTop) + (index / Columns * Units(in layout, CardPitch)),
            width,
            Units(in layout, CardHeight));
    }

    /// <summary>Gets the words of a card: right of the icon, clear of the card's edge.</summary>
    public static RectangleF GetCardTextRect(in PlayerModalLayout layout, int index)
    {
        RectangleF card = GetCardRect(in layout, index);
        float left = card.X + Units(in layout, TextInset);
        return new RectangleF(left, card.Y, card.Right - Units(in layout, UiMetrics.Space2) - left, card.Height);
    }

    /// <summary>The socket of a card's skill icon, centred on the card's left column.</summary>
    public static RectangleF GetIconSocketRect(in PlayerModalLayout layout, int index)
    {
        RectangleF card = GetCardRect(in layout, index);
        float size = SkillGlyphRenderer.SlotPixels(38f, layout.Scale);
        return new RectangleF(card.X + Units(in layout, UiMetrics.Space2), card.Y + MathF.Round((card.Height - size) * 0.5f), size, size);
    }

    /// <summary>The Skill Master's train button, at the right of the card's name.</summary>
    public static RectangleF GetTrainButtonRect(in PlayerModalLayout layout, int index)
    {
        RectangleF card = GetCardRect(in layout, index);
        float width = Units(in layout, 68f);
        return new RectangleF(card.Right - width - Units(in layout, 6f), card.Y + Units(in layout, 5f), width, Units(in layout, 22f));
    }

    public static RectangleF GetBarStripRect(in PlayerModalLayout layout)
    {
        float height = Units(in layout, StripHeight);
        return new RectangleF(layout.ContentX, layout.ContentY + layout.ContentH - height, layout.ContentW, height);
    }

    public static RectangleF GetBarSlotRect(in PlayerModalLayout layout, int slotIndex)
    {
        RectangleF strip = GetBarStripRect(in layout);
        float slot = SkillGlyphRenderer.SlotPixels(30f, layout.Scale);
        float gap = Units(in layout, UiMetrics.Space1);
        float start = strip.Right - Units(in layout, UiMetrics.Space2) - ((HudBarLayout.SkillBarSlotCount * (slot + gap)) - gap);
        return new RectangleF(start + (slotIndex * (slot + gap)), strip.Y + MathF.Round((strip.Height - slot) * 0.5f), slot, slot);
    }

    private static float Units(in PlayerModalLayout layout, float units) => MathF.Round(units * layout.Scale);
}
