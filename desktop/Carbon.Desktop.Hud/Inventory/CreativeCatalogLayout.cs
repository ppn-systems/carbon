// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Character;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Pure screen-space rectangles for the right-hand Creative Mode item catalog pane (<c>404px</c> unscaled,
/// responsive via <see cref="PlayerModalLayout.Scale"/>, ADR-078).
/// </summary>
internal static class CreativeCatalogLayout
{
    internal const float BaseGap = 14f;
    internal const float BasePaneWidth = 404f;
    internal const float BaseSlotSize = 48f;
    internal const float BaseSlotGap = 4f;
    internal const float BaseIconSize = 36f;
    internal const int TabCount = 7;

    internal static RectangleF GetPaneRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float x = layout.ContentX + layout.ContentW + MathF.Round(BaseGap * s);
        float w = MathF.Round(BasePaneWidth * s);
        return new RectangleF(x, layout.ContentY, w, layout.ContentH);
    }

    internal static RectangleF GetCollapseButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float size = MathF.Round(26f * s);
        float x = layout.Ox + layout.PanelW - MathF.Round(16f * s) - size;
        float y = layout.Oy + MathF.Round(6f * s);
        return new RectangleF(x, y, size, size);
    }

    internal static RectangleF GetSearchBoxRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float trashW = MathF.Round(34f * s);
        float gap = MathF.Round(6f * s);
        float h = MathF.Round(30f * s);
        return new RectangleF(pane.X + pad, pane.Y + pad, pane.Width - (pad * 2f) - trashW - gap, h);
    }

    internal static RectangleF GetClearSearchRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF search = GetSearchBoxRect(in layout);
        float size = MathF.Round(22f * s);
        return new RectangleF(search.Right - size - MathF.Round(4f * s), search.Y + MathF.Floor((search.Height - size) * 0.5f), size, size);
    }

    internal static RectangleF GetTrashButtonRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        RectangleF search = GetSearchBoxRect(in layout);
        float pad = MathF.Round(8f * s);
        float w = MathF.Round(34f * s);
        return new RectangleF(pane.Right - pad - w, search.Y, w, search.Height);
    }

    internal static RectangleF GetTabRect(in PlayerModalLayout layout, int tabIndex)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        RectangleF search = GetSearchBoxRect(in layout);
        float pad = MathF.Round(8f * s);
        float gap = MathF.Round(3f * s);
        float totalW = pane.Width - (pad * 2f);
        float tabW = MathF.Floor((totalW - (gap * (TabCount - 1))) / TabCount);
        float y = search.Bottom + MathF.Round(6f * s);
        float h = MathF.Round(26f * s);
        return new RectangleF(pane.X + pad + (tabIndex * (tabW + gap)), y, tabW, h);
    }

    internal static RectangleF GetGridSlotRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        RectangleF tab0 = GetTabRect(in layout, 0);
        float pad = MathF.Round(8f * s);
        float slotSize = MathF.Round(BaseSlotSize * s);
        float slotGap = MathF.Round(BaseSlotGap * s);
        float gridY = tab0.Bottom + MathF.Round(8f * s);
        int col = index % CreativeCatalogState.GridColumns;
        int row = index / CreativeCatalogState.GridColumns;
        return new RectangleF(
            pane.X + pad + (col * (slotSize + slotGap)),
            gridY + (row * (slotSize + slotGap)),
            slotSize,
            slotSize);
    }

    internal static RectangleF GetScrollbarTrackRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        RectangleF first = GetGridSlotRect(in layout, 0);
        RectangleF last = GetGridSlotRect(in layout, CreativeCatalogState.VisibleSlots - 1);
        float pad = MathF.Round(8f * s);
        float trackW = MathF.Round(8f * s);
        return new RectangleF(pane.Right - pad - trackW, first.Y, trackW, last.Bottom - first.Y);
    }

    internal static RectangleF GetFooterHintRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF pane = GetPaneRect(in layout);
        float pad = MathF.Round(8f * s);
        float h = MathF.Round(24f * s);
        return new RectangleF(pane.X + pad, pane.Bottom - pad - h, pane.Width - (pad * 2f), h);
    }
}
