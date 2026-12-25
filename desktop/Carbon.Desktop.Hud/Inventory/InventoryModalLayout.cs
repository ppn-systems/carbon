// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Screen rectangles of the inventory window: a stage that stands on the columns of the bag (helmet, chest and legs in
/// the first, the figure in the next two, boots and two rings in the fourth, the hero's card in the rest) over the bag.
/// </summary>
internal static class InventoryModalLayout
{
    internal const float StageHeight = 176f;
    internal const float StageGap = 12f;
    internal const float HeaderButtonHeight = 26f;
    internal const float StatRowHeight = 18f;
    internal const float ActionHeight = 28f;

    private const float Pitch = ItemCell.Large + ItemCell.Gap;
    private const float ContentWidth = (BagGrid.Columns * Pitch) - ItemCell.Gap;
    private const float SortWidth = 80f;
    private const float QuickStackWidth = 128f;
    private const int StageColumnCells = 3;

    /// <summary>
    /// Computes the window, 568x516 units; in creative mode it widens by the gutter of the scroll bar and the destroy
    /// slot and leaves room above for the tabs (ADR-078).
    /// </summary>
    internal static PlayerModalLayout Compute(int viewportWidth, int viewportHeight, bool showCreativeCatalog)
    {
        float contentHeight = StageHeight + StageGap + new BagGrid(Vector2.Zero, ItemCellSize.Large).Height;
        float panelWidth = ContentWidth + (UiMetrics.WindowInset * 2f) + (showCreativeCatalog ? CreativeCatalogLayout.BaseRightGutter : 0f);
        float panelHeight = UiMetrics.WindowContentTop + contentHeight + UiMetrics.WindowInset;
        float minTop = showCreativeCatalog ? CreativeCatalogLayout.BaseTabProtrude + 8f : 8f;

        float ox = MathF.Floor((viewportWidth - panelWidth) * 0.5f);
        float oy = MathF.Max(minTop, MathF.Floor((viewportHeight - panelHeight + (showCreativeCatalog ? minTop : 0f)) * 0.5f));
        return new PlayerModalLayout(
            1f, 1f, 1.15f, ox, oy, panelWidth, panelHeight, ox + UiMetrics.WindowInset, oy + UiMetrics.WindowContentTop, ContentWidth, contentHeight);
    }

    /// <summary>Gets the stage above the bag.</summary>
    internal static RectangleF GetStageRect(in PlayerModalLayout layout) => new(layout.ContentX, layout.ContentY, layout.ContentW, StageHeight);

    /// <summary>Gets the figure's card, on the second and third column of the bag.</summary>
    internal static RectangleF GetPaperDollRect(in PlayerModalLayout layout) =>
        new(layout.ContentX + Pitch, layout.ContentY, (2f * ItemCell.Large) + ItemCell.Gap, StageHeight);

    /// <summary>Gets the bag under the stage.</summary>
    internal static BagGrid GetBag(in PlayerModalLayout layout) =>
        new(new Vector2(layout.ContentX, layout.ContentY + StageHeight + StageGap), ItemCellSize.Large);

    /// <summary>Gets the cell of an inventory slot: the hotbar and the bag, then the six worn pieces on the stage.</summary>
    internal static RectangleF GetSlotRect(in PlayerModalLayout layout, int slotIndex)
    {
        if (slotIndex < PlayerInventoryLayout.BagLimit)
        {
            return GetBag(in layout).SlotRect(slotIndex);
        }

        int worn = slotIndex - PlayerInventoryLayout.BagLimit;
        int column = worn < StageColumnCells ? 0 : 3;
        return new RectangleF(
            layout.ContentX + (column * Pitch), layout.ContentY + (worn % StageColumnCells * Pitch), ItemCell.Large, ItemCell.Large);
    }

    /// <summary>Gets the hero's card, on the last five columns of the bag.</summary>
    internal static RectangleF GetSummaryCardRect(in PlayerModalLayout layout)
    {
        float left = layout.ContentX + (4f * Pitch);
        return new RectangleF(left, layout.ContentY, layout.ContentX + layout.ContentW - left, StageHeight);
    }

    /// <summary>Gets the sort button, in the header just left of the close button.</summary>
    internal static RectangleF GetSortButtonRect(in PlayerModalLayout layout)
    {
        RectangleF close = UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale);
        return new RectangleF(close.X - 8f - SortWidth, MathF.Floor(close.Y + ((close.Height - HeaderButtonHeight) * 0.5f)), SortWidth, HeaderButtonHeight);
    }

    /// <summary>Gets the quick stack button, left of the sort button.</summary>
    internal static RectangleF GetQuickStackButtonRect(in PlayerModalLayout layout)
    {
        RectangleF sort = GetSortButtonRect(in layout);
        return new RectangleF(sort.X - 8f - QuickStackWidth, sort.Y, QuickStackWidth, sort.Height);
    }

    internal static RectangleF GetCharacterDetailsButtonRect(in PlayerModalLayout layout) => GetActionRect(in layout, right: false);

    internal static RectangleF GetSkillsButtonRect(in PlayerModalLayout layout) => GetActionRect(in layout, right: true);

    private static RectangleF GetActionRect(in PlayerModalLayout layout, bool right)
    {
        RectangleF card = GetSummaryCardRect(in layout);
        float width = MathF.Floor((card.Width - (UiMetrics.CardInset * 2f) - UiMetrics.WindowCardGap) * 0.5f);
        float x = right ? card.Right - UiMetrics.CardInset - width : card.X + UiMetrics.CardInset;
        return new RectangleF(x, card.Bottom - UiMetrics.CardInset - ActionHeight, width, ActionHeight);
    }
}
