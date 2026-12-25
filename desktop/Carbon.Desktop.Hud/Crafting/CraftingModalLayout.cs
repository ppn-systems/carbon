// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The rectangles of the crafting window, in units from its origin (<see cref="PlayerModalTabs.ComputeCraftingLayout"/>):
/// the tabs under the header, the filter line and nine recipes on the left, the chosen recipe on the right.
/// </summary>
internal static class CraftingModalLayout
{
    /// <summary>Recipes the list shows at once.</summary>
    internal const int VisibleRows = 9;

    /// <summary>Ingredient rows the pane has room for.</summary>
    internal const int MaxIngredientRows = 10;

    private const float ListWidth = 300f;
    private const float ReadyWidth = 72f;
    private const float SearchWidth = 144f;
    private const float PinWidth = 72f;
    private const float CraftWidth = 140f;
    private const float StepperWidth = 144f;

    internal static RectangleF GetTabsRect(in PlayerModalLayout layout) => new(layout.ContentX, layout.ContentY, layout.ContentW, UiTabStrip.Height);

    internal static RectangleF GetFilterTabRect(in PlayerModalLayout layout, int index) =>
        UiTabStrip.TabRect(GetTabsRect(in layout), index, CraftingText.TabKeys.Length);

    internal static RectangleF GetReadyRect(in PlayerModalLayout layout) =>
        new(layout.ContentX, layout.ContentY + UiTabStrip.Height + UiMetrics.Space2, ReadyWidth, UiTextField.Height);

    internal static RectangleF GetSearchRect(in PlayerModalLayout layout)
    {
        RectangleF ready = GetReadyRect(in layout);
        return new RectangleF(ready.Right + UiMetrics.Space2, ready.Y, SearchWidth, ready.Height);
    }

    internal static RectangleF GetCountRect(in PlayerModalLayout layout)
    {
        RectangleF search = GetSearchRect(in layout);
        return new RectangleF(search.Right + UiMetrics.Space1, search.Y, layout.ContentX + ListWidth - search.Right - UiMetrics.Space1, search.Height);
    }

    internal static RectangleF GetListCardRect(in PlayerModalLayout layout)
    {
        float top = GetReadyRect(in layout).Bottom + UiMetrics.Space2;
        return new RectangleF(layout.ContentX, top, ListWidth, layout.ContentY + layout.ContentH - top);
    }

    internal static RectangleF GetListBounds(in PlayerModalLayout layout)
    {
        RectangleF card = GetListCardRect(in layout);
        float height = ((VisibleRows - 1) * ItemRow.Pitch) + ItemRow.Height;
        return new RectangleF(
            card.X + UiMetrics.Space1,
            card.Y + MathF.Floor((card.Height - height) * 0.5f),
            card.Width - UiScrollBar.Width - (UiMetrics.Space1 * 3f),
            height);
    }

    internal static RectangleF GetScrollTrackRect(in PlayerModalLayout layout)
    {
        RectangleF bounds = GetListBounds(in layout);
        return new RectangleF(bounds.Right + UiMetrics.Space1, bounds.Y, UiScrollBar.Width, bounds.Height);
    }

    internal static RectangleF GetRecipeRowRect(in PlayerModalLayout layout, int shownIndex)
    {
        RectangleF bounds = GetListBounds(in layout);
        return new RectangleF(bounds.X, bounds.Y + (shownIndex * ItemRow.Pitch), bounds.Width, ItemRow.Height);
    }

    internal static RectangleF GetRightPaneRect(in PlayerModalLayout layout)
    {
        float left = layout.ContentX + ListWidth + UiMetrics.WindowCardGap;
        float top = GetReadyRect(in layout).Y;
        return new RectangleF(left, top, layout.ContentX + layout.ContentW - left, layout.ContentY + layout.ContentH - top);
    }

    internal static RectangleF GetOutputIconRect(in PlayerModalLayout layout)
    {
        RectangleF pane = GetRightPaneRect(in layout);
        return new RectangleF(pane.X + UiMetrics.CardInset, pane.Y + UiMetrics.CardInset, ItemCell.Large, ItemCell.Large);
    }

    internal static RectangleF GetPinRect(in PlayerModalLayout layout)
    {
        RectangleF pane = GetRightPaneRect(in layout);
        return new RectangleF(pane.Right - UiMetrics.CardInset - PinWidth, pane.Y + UiMetrics.CardInset, PinWidth, 24f);
    }

    internal static RectangleF GetUseRect(in PlayerModalLayout layout)
    {
        RectangleF cell = GetOutputIconRect(in layout);
        RectangleF pane = GetRightPaneRect(in layout);
        return new RectangleF(cell.X, cell.Bottom + 6f, pane.Width - (UiMetrics.CardInset * 2f), 34f);
    }

    internal static RectangleF GetIngredientRect(in PlayerModalLayout layout, int index)
    {
        RectangleF use = GetUseRect(in layout);
        return new RectangleF(use.X, use.Bottom + UiMetrics.Space2 + (index * ItemRow.CompactPitch), use.Width, ItemRow.CompactHeight);
    }

    internal static RectangleF GetCraftButtonRect(in PlayerModalLayout layout)
    {
        RectangleF pane = GetRightPaneRect(in layout);
        return new RectangleF(pane.Right - UiMetrics.CardInset - CraftWidth, pane.Bottom - UiMetrics.Space2 - 32f, CraftWidth, 32f);
    }

    internal static RectangleF GetReasonRect(in PlayerModalLayout layout)
    {
        RectangleF craft = GetCraftButtonRect(in layout);
        float left = GetRightPaneRect(in layout).X + UiMetrics.CardInset;
        return new RectangleF(left, craft.Y, craft.X - UiMetrics.Space2 - left, craft.Height);
    }

    internal static RectangleF GetStepperRect(in PlayerModalLayout layout)
    {
        RectangleF craft = GetCraftButtonRect(in layout);
        return new RectangleF(
            GetRightPaneRect(in layout).X + UiMetrics.CardInset,
            craft.Y - UiMetrics.Space1 - UiStepper.Height,
            StepperWidth,
            UiStepper.Height);
    }

    internal static RectangleF GetFeeRect(in PlayerModalLayout layout)
    {
        RectangleF stepper = GetStepperRect(in layout);
        float right = GetRightPaneRect(in layout).Right - UiMetrics.CardInset;
        return new RectangleF(stepper.Right + UiMetrics.Space3, stepper.Y, right - stepper.Right - UiMetrics.Space3, stepper.Height);
    }

    internal static Vector2 Center(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
