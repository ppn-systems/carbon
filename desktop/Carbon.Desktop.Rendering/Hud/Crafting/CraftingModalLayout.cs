// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Hud.Character;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Crafting;

/// <summary>
/// Rectangles of the crafting tab (<see cref="CraftingModalWidget"/>) inside the player window: filter tabs, recipe list,
/// showcase, ingredients and craft buttons. Pure geometry shared by drawing and hit-testing; extracted from the widget
/// with values unchanged.
/// </summary>
internal static class CraftingModalLayout
{
    internal static RectangleF GetFilterTabRect(in PlayerModalLayout layout, int tabIndex)
    {
        float s = layout.Scale;
        float filterW = MathF.Round(90f * s);
        float gap = MathF.Round(4f * s);
        float catsTotalW = layout.ContentW - filterW - MathF.Round(8f * s);
        float tabW = MathF.Floor((catsTotalW - ((CraftingText.TabKeys.Length - 1) * gap)) / CraftingText.TabKeys.Length);
        float x = layout.ContentX + (tabIndex * (tabW + gap));
        float w = tabIndex == CraftingText.TabKeys.Length - 1 ? layout.ContentX + catsTotalW - x : tabW;
        return new RectangleF(x, layout.ContentY, w, MathF.Round(28f * s));
    }

    internal static RectangleF GetCraftableFilterRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float filterW = MathF.Round(90f * s);
        return new RectangleF(layout.ContentX + layout.ContentW - filterW, layout.ContentY, filterW, MathF.Round(28f * s));
    }

    internal static RectangleF GetLeftPaneRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float topOffset = MathF.Round(36f * s);
        return new RectangleF(layout.ContentX, layout.ContentY + topOffset, MathF.Round(266f * s), layout.ContentH - topOffset);
    }

    internal static RectangleF GetRightPaneRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float topOffset = MathF.Round(36f * s);
        float leftW = MathF.Round(266f * s);
        float gap = MathF.Round(10f * s);
        return new RectangleF(layout.ContentX + leftW + gap, layout.ContentY + topOffset, layout.ContentW - leftW - gap, layout.ContentH - topOffset);
    }

    internal static RectangleF GetShowcaseCardRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        return new RectangleF(rightPane.X + pad, rightPane.Y + pad, rightPane.Width - (pad * 2f), MathF.Round(74f * s));
    }

    internal static RectangleF GetOutputIconRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        float size = MathF.Round(56f * s);
        return new RectangleF(showcase.X + MathF.Round(9f * s), showcase.Y + MathF.Round(9f * s), size, size);
    }

    internal static RectangleF GetStatStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        return new RectangleF(showcase.X, showcase.Bottom + MathF.Round(8f * s), showcase.Width, MathF.Round(28f * s));
    }

    internal static RectangleF GetRecipeRowRect(in PlayerModalLayout layout, int shownIndex)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        float rowW = leftPane.Width - (pad * 2f) - scrollW - MathF.Round(6f * s);
        return new RectangleF(
            leftPane.X + pad,
            leftPane.Y + pad + (shownIndex * MathF.Round(56f * s)),
            rowW,
            MathF.Round(52f * s));
    }

    internal static RectangleF GetScrollUpRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        return new RectangleF(leftPane.Right - pad - scrollW, leftPane.Y + pad, scrollW, MathF.Round(22f * s));
    }

    internal static RectangleF GetScrollDownRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        float scrollH = MathF.Round(22f * s);
        return new RectangleF(leftPane.Right - pad - scrollW, leftPane.Bottom - pad - scrollH, scrollW, scrollH);
    }

    /// <summary>
    /// Lays out ingredient row <paramref name="index"/> of <paramref name="count"/> between the stats strip and the craft
    /// buttons. Rows keep their natural 38px height (44px pitch) and shrink evenly only when every row would not fit.
    /// </summary>
    internal static RectangleF GetIngredientRect(in PlayerModalLayout layout, int index, int count)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float top = rightPane.Y + MathF.Round(154f * s);
        float bottom = GetCraft1ButtonRect(in layout).Y - MathF.Round(10f * s);
        float gap = MathF.Round(6f * s);
        float naturalPitch = MathF.Round(44f * s);
        float pitch = MathF.Floor(MathF.Min(naturalPitch, (bottom - top + gap) / Math.Max(1, count)));
        return new RectangleF(
            rightPane.X + pad,
            top + (index * pitch),
            rightPane.Width - (pad * 2f),
            MathF.Max(1f, pitch - gap));
    }

    internal static RectangleF GetCraft1ButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float gap = MathF.Round(8f * s);
        float totalW = rightPane.Width - (pad * 2f);
        float btnW = MathF.Floor((totalW - gap) * 0.56f);
        float btnH = MathF.Round(38f * s);
        return new RectangleF(rightPane.X + pad, rightPane.Bottom - pad - btnH, btnW, btnH);
    }

    internal static RectangleF GetCraft5ButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float gap = MathF.Round(8f * s);
        float totalW = rightPane.Width - (pad * 2f);
        float w1 = MathF.Floor((totalW - gap) * 0.56f);
        float btnW = totalW - gap - w1;
        float btnH = MathF.Round(38f * s);
        return new RectangleF(rightPane.Right - pad - btnW, rightPane.Bottom - pad - btnH, btnW, btnH);
    }
}
