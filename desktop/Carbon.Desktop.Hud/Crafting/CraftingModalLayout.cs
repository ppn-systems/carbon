// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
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
    private const float CountWidth = 160f;
    private const float CountWidthBesideSwitch = 120f;
    private const float AllWidth = 96f;
    private const float PinWidth = 72f;
    private const float StageSide = 96f;
    private const float CraftWidth = 140f;
    private const float StepperWidth = 144f;

    internal static RectangleF GetTabsRect(in PlayerModalLayout layout) => new(layout.ContentX, layout.ContentY, layout.ContentW, UiTabStrip.Height);

    internal static RectangleF GetFilterTabRect(in PlayerModalLayout layout, int index) =>
        UiTabStrip.TabRect(GetTabsRect(in layout), index, CraftingText.TabKeys.Length);

    internal static RectangleF GetReadyRect(in PlayerModalLayout layout) =>
        new(layout.ContentX, layout.ContentY + UiTabStrip.Height + UiMetrics.Space2, ReadyWidth, UiTextField.Height);

    /// <summary>Gets the button that lists every recipe again, shown while a station's alone are listed.</summary>
    internal static RectangleF GetAllRect(in PlayerModalLayout layout)
    {
        RectangleF ready = GetReadyRect(in layout);
        return new RectangleF(ready.Right + UiMetrics.Space2, ready.Y, AllWidth, ready.Height);
    }

    internal static RectangleF GetSearchRect(in PlayerModalLayout layout, bool station = false)
    {
        RectangleF before = station ? GetAllRect(in layout) : GetReadyRect(in layout);
        return new RectangleF(before.Right + UiMetrics.Space2, before.Y, layout.ContentX + ListWidth - before.Right - UiMetrics.Space2, before.Height);
    }

    /// <summary>
    /// Gets where the count of recipes stands: in the title bar, left of the station's switch, or of the close cross
    /// without one (<paramref name="headerRight"/>).
    /// </summary>
    internal static RectangleF GetCountRect(in PlayerModalLayout layout, float headerRight = 0f)
    {
        RectangleF window = PlayerModalTabs.WindowRect(in layout);
        RectangleF close = UiWindowFrame.CloseRect(in window);
        bool switched = headerRight > 0f && headerRight < close.X;
        float right = switched ? headerRight : close.X;
        // Beside a switch the count takes less room, so that the title stays whole.
        float width = switched ? CountWidthBesideSwitch : CountWidth;
        return new RectangleF(right - UiMetrics.Space2 - width, close.Y, width, close.Height);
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

    internal static RectangleF GetRightPaneRect(in PlayerModalLayout layout)
    {
        float left = layout.ContentX + ListWidth + UiMetrics.WindowCardGap;
        float top = GetReadyRect(in layout).Y;
        return new RectangleF(left, top, layout.ContentX + layout.ContentW - left, layout.ContentY + layout.ContentH - top);
    }

    /// <summary>Gets the stage of what the recipe makes: the head of the pane is as high.</summary>
    internal static RectangleF GetStageRect(in PlayerModalLayout layout)
    {
        RectangleF pane = GetRightPaneRect(in layout);
        return new RectangleF(pane.X + UiMetrics.CardInset, pane.Y + UiMetrics.CardInset, StageSide, StageSide);
    }

    /// <summary>Gets the pin, at the foot: the head has its whole width for the name.</summary>
    internal static RectangleF GetPinRect(in PlayerModalLayout layout)
    {
        RectangleF stepper = GetStepperRect(in layout);
        return new RectangleF(stepper.Right + UiMetrics.Space3, stepper.Y, PinWidth, stepper.Height);
    }

    internal static RectangleF GetUseRect(in PlayerModalLayout layout)
    {
        RectangleF stage = GetStageRect(in layout);
        float left = stage.Right + UiMetrics.Space2;
        return new RectangleF(left, stage.Y + 30f, GetRightPaneRect(in layout).Right - UiMetrics.CardInset - left, 36f);
    }

    internal static RectangleF GetIngredientRect(in PlayerModalLayout layout, int index)
    {
        RectangleF stage = GetStageRect(in layout);
        float width = GetRightPaneRect(in layout).Width - (UiMetrics.CardInset * 2f);
        return new RectangleF(stage.X, stage.Bottom + UiMetrics.Space2 + (index * ItemRow.CompactPitch), width, ItemRow.CompactHeight);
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
        RectangleF pin = GetPinRect(in layout);
        float right = GetRightPaneRect(in layout).Right - UiMetrics.CardInset;
        return new RectangleF(pin.Right + UiMetrics.Space2, pin.Y, right - pin.Right - UiMetrics.Space2, pin.Height);
    }

    internal static Vector2 Center(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
