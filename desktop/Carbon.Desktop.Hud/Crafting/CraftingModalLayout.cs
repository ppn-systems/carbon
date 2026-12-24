// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Character;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// Rectangles of the crafting tab (<see cref="CraftingModalWidget"/>) inside the player window: filter tabs, recipe list,
/// search box, showcase, ingredients, quantity and craft button. Pure geometry shared by drawing and hit-testing.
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

    /// <summary>The button that pins the selected recipe, in the top right corner of its card.</summary>
    internal static RectangleF GetPinRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        float width = MathF.Round(76f * s);
        return new RectangleF(showcase.Right - width - MathF.Round(6f * s), showcase.Y + MathF.Round(6f * s), width, MathF.Round(26f * s));
    }

    internal static RectangleF GetStatStripRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF showcase = GetShowcaseCardRect(in layout);
        return new RectangleF(showcase.X, showcase.Bottom + MathF.Round(8f * s), showcase.Width, MathF.Round(28f * s));
    }

    internal static RectangleF GetSearchRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        return new RectangleF(leftPane.X + pad, leftPane.Y + pad, leftPane.Width - (pad * 2f), MathF.Round(28f * s));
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
            GetSearchRect(in layout).Bottom + MathF.Round(6f * s) + (shownIndex * MathF.Round(52f * s)),
            rowW,
            MathF.Round(48f * s));
    }

    internal static RectangleF GetScrollUpRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF leftPane = GetLeftPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float scrollW = MathF.Round(18f * s);
        return new RectangleF(leftPane.Right - pad - scrollW, GetSearchRect(in layout).Bottom + MathF.Round(6f * s), scrollW, MathF.Round(22f * s));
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
    /// Lays out ingredient row <paramref name="index"/> of <paramref name="count"/> between the stats strip and the reason
    /// line. Rows keep their natural 38px height (44px pitch) and shrink evenly only when every row would not fit.
    /// </summary>
    internal static RectangleF GetIngredientRect(in PlayerModalLayout layout, int index, int count)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float top = rightPane.Y + MathF.Round(154f * s);
        float bottom = GetReasonRect(in layout).Y - MathF.Round(4f * s);
        float gap = MathF.Round(6f * s);
        float naturalPitch = MathF.Round(44f * s);
        float pitch = MathF.Floor(MathF.Min(naturalPitch, (bottom - top + gap) / Math.Max(1, count)));
        return new RectangleF(
            rightPane.X + pad,
            top + (index * pitch),
            rightPane.Width - (pad * 2f),
            MathF.Max(1f, pitch - gap));
    }

    /// <summary>The line saying why the recipe cannot be crafted, above the quantity row.</summary>
    internal static RectangleF GetReasonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF row = GetMinusRect(in layout);
        float height = MathF.Round(20f * s);
        float pad = MathF.Round(12f * s);
        RectangleF rightPane = GetRightPaneRect(in layout);
        return new RectangleF(rightPane.X + pad, row.Y - height - MathF.Round(4f * s), rightPane.Width - (pad * 2f), height);
    }

    internal static RectangleF GetMinusRect(in PlayerModalLayout layout) => GetActionRect(in layout, 0f, 34f);

    internal static RectangleF GetQuantityRect(in PlayerModalLayout layout) => GetActionRect(in layout, 38f, 40f);

    internal static RectangleF GetPlusRect(in PlayerModalLayout layout) => GetActionRect(in layout, 82f, 34f);

    internal static RectangleF GetMaxRect(in PlayerModalLayout layout) => GetActionRect(in layout, 120f, 64f);

    internal static RectangleF GetCraftButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        RectangleF max = GetMaxRect(in layout);
        float x = max.Right + MathF.Round(8f * s);
        return new RectangleF(x, max.Y, rightPane.Right - MathF.Round(12f * s) - x, max.Height);
    }

    // A control of the bottom row, at an unscaled offset from the pane's inner left edge.
    private static RectangleF GetActionRect(in PlayerModalLayout layout, float offset, float width)
    {
        float s = layout.Scale;
        RectangleF rightPane = GetRightPaneRect(in layout);
        float pad = MathF.Round(12f * s);
        float height = MathF.Round(38f * s);
        return new RectangleF(rightPane.X + pad + MathF.Round(offset * s), rightPane.Bottom - pad - height, MathF.Round(width * s), height);
    }
}
