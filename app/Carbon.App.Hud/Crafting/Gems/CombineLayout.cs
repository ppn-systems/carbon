// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using static Carbon.App.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// The rectangles of the combine page (ADR-226): it takes both cards of the forge window, with its title and the way back
/// on top and under them the kinds in two columns, each a row of its levels with its two buttons.
/// </summary>
internal static class CombineLayout
{
    internal const int RowsPerColumn = (Gem.Kinds + 1) / 2;

    private const float HeaderHeight = 32f;
    private const float RowPitch = 64f;
    private const float NameHeight = 16f;
    private const float CellTop = NameHeight + 2f;
    private const float CellPitch = ItemCell.Medium + ItemCell.Gap;
    private const float CellsWidth = (Gem.Levels * CellPitch) - ItemCell.Gap;
    private const float ButtonGap = 2f;
    private const float ButtonHeight = (ItemCell.Medium - ButtonGap) * 0.5f;
    private const float BackWidth = 160f;
    private const float BackHeight = 26f;

    /// <summary>The card of the page: where the gear list and the work card stand.</summary>
    internal static RectangleF PageRect(float ox, float oy)
    {
        RectangleF list = GetListCardRect(ox, oy);
        RectangleF detail = GetDetailCardRect(ox, oy);
        return new RectangleF(list.X, list.Y, detail.Right - list.X, detail.Height);
    }

    internal static RectangleF TitleRect(float ox, float oy)
    {
        RectangleF page = PageRect(ox, oy);
        float left = page.X + UiMetrics.CardInset;
        return new RectangleF(left, page.Y + UiMetrics.Space1, BackRect(ox, oy).X - UiMetrics.Space3 - left, HeaderHeight);
    }

    internal static RectangleF BackRect(float ox, float oy)
    {
        RectangleF page = PageRect(ox, oy);
        return new RectangleF(page.Right - UiMetrics.CardInset - BackWidth, page.Y + UiMetrics.Space2, BackWidth, BackHeight);
    }

    /// <summary>The name of the picked gem of <paramref name="kind"/> and how many of it are held and needed.</summary>
    internal static RectangleF NameRect(float ox, float oy, GemKind kind)
    {
        RectangleF row = RowRect(ox, oy, kind);
        return new RectangleF(row.X, row.Y, row.Width, NameHeight);
    }

    internal static RectangleF CellRect(float ox, float oy, GemKind kind, int level)
    {
        RectangleF row = RowRect(ox, oy, kind);
        return new RectangleF(row.X + ((level - 1) * CellPitch), row.Y + CellTop, ItemCell.Medium, ItemCell.Medium);
    }

    internal static RectangleF OneRect(float ox, float oy, GemKind kind)
    {
        RectangleF row = RowRect(ox, oy, kind);
        float left = row.X + CellsWidth + UiMetrics.Space2;
        return new RectangleF(left, row.Y + CellTop, row.Right - left, ButtonHeight);
    }

    internal static RectangleF AllRect(float ox, float oy, GemKind kind)
    {
        RectangleF one = OneRect(ox, oy, kind);
        return new RectangleF(one.X, one.Bottom + ButtonGap, one.Width, one.Height);
    }

    private static RectangleF RowRect(float ox, float oy, GemKind kind)
    {
        RectangleF page = PageRect(ox, oy);
        float width = (page.Width - (UiMetrics.CardInset * 2f) - UiMetrics.Space3) * 0.5f;
        int column = (int)kind / RowsPerColumn;
        int row = (int)kind % RowsPerColumn;
        return new RectangleF(
            page.X + UiMetrics.CardInset + (column * (width + UiMetrics.Space3)),
            page.Y + UiMetrics.Space1 + HeaderHeight + (row * RowPitch),
            width,
            RowPitch);
    }
}
