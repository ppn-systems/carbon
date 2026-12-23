// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Pure screen-space rectangles for the Minecraft-style Creative Inventory:
/// 8 protruding top icon tabs (6 category tabs left + Search &amp; Survival Inventory tabs right),
/// a <c>9x5</c> item grid aligned 1:1 above the <c>1x9</c> hotbar, a draggable right scrollbar,
/// and a <c>56x56</c> red Destroy-Item slot beside Hotbar slot 9 (ADR-078).
/// </summary>
internal static class CreativeCatalogLayout
{
    internal const float BaseRightGutter = 64f; // 8px gap + 56px scrollbar/destroy column
    internal const float BaseGutterGap = 8f;
    internal const float BaseSlotSize = InventoryModalLayout.BaseSlotSize; // 56f
    internal const float BaseSlotGap = InventoryModalLayout.BaseSlotGap; // 5f
    internal const float BaseIconSize = InventoryModalLayout.BaseBagIconSize; // 44f
    internal const float BaseTabSize = 44f;
    internal const float BaseTabGap = 4f;
    internal const float BaseTabProtrude = 38f;
    internal const int TabCount = 8;

    internal static RectangleF GetTabRect(in PlayerModalLayout layout, int tabIndex, bool active)
    {
        float s = layout.Scale;
        float tabW = MathF.Round(BaseTabSize * s);
        float tabGap = MathF.Round(BaseTabGap * s);
        float sideInset = MathF.Round(14f * s);
        float protrude = MathF.Round((active ? BaseTabProtrude : 33f) * s);
        float tabH = MathF.Round((active ? 42f : 35f) * s);
        float y = layout.Oy - protrude;

        float x = tabIndex < 6
            ? layout.Ox + sideInset + (tabIndex * (tabW + tabGap))
            : layout.Ox + layout.PanelW - sideInset - ((TabCount - tabIndex) * tabW) - ((TabCount - 1 - tabIndex) * tabGap);

        return new RectangleF(x, y, tabW, tabH);
    }

    internal static RectangleF GetSearchBoxRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        float fullRight = layout.ContentX + layout.ContentW + MathF.Round(BaseRightGutter * s);
        float width = MathF.Round(276f * s);
        float height = MathF.Round(26f * s);
        float y = layout.Oy + MathF.Round(6f * s);
        // The window's close button takes the header's right end.
        float closeReserve = MathF.Round(24f * s);
        return new RectangleF(fullRight - width - closeReserve, y, width, height);
    }

    internal static RectangleF GetClearSearchRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF search = GetSearchBoxRect(in layout);
        float size = MathF.Round(20f * s);
        return new RectangleF(
            search.Right - size - MathF.Round(4f * s),
            search.Y + MathF.Floor((search.Height - size) * 0.5f),
            size,
            size);
    }

    internal static RectangleF GetGridSlotRect(in PlayerModalLayout layout, int index)
    {
        float s = layout.Scale;
        float slotSize = MathF.Round(BaseSlotSize * s);
        float slotGap = MathF.Round(BaseSlotGap * s);
        float gridY = layout.ContentY + MathF.Round(14f * s);
        int col = index % CreativeCatalogState.GridColumns;
        int row = index / CreativeCatalogState.GridColumns;
        return new RectangleF(
            layout.ContentX + (col * (slotSize + slotGap)),
            gridY + (row * (slotSize + slotGap)),
            slotSize,
            slotSize);
    }

    internal static RectangleF GetCatalogAreaRect(in PlayerModalLayout layout)
    {
        RectangleF first = GetGridSlotRect(in layout, 0);
        RectangleF track = GetScrollbarTrackRect(in layout);
        return new RectangleF(first.X, first.Y, track.Right - first.X, track.Height);
    }

    internal static RectangleF GetScrollbarTrackRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF first = GetGridSlotRect(in layout, 0);
        RectangleF last = GetGridSlotRect(in layout, CreativeCatalogState.VisibleSlots - 1);
        float gutterX = layout.ContentX + layout.ContentW + MathF.Round(BaseGutterGap * s);
        float slotSize = MathF.Round(BaseSlotSize * s);
        float trackW = MathF.Round(22f * s);
        float x = gutterX + MathF.Floor((slotSize - trackW) * 0.5f);
        return new RectangleF(x, first.Y, trackW, last.Bottom - first.Y);
    }

    internal static RectangleF GetScrollbarThumbRect(in PlayerModalLayout layout, int scrollRow, int totalRows, int maxScroll)
    {
        float s = layout.Scale;
        RectangleF track = GetScrollbarTrackRect(in layout);
        if (maxScroll <= 0 || totalRows <= CreativeCatalogState.GridRows)
        {
            return track;
        }

        float frac = Math.Clamp((float)CreativeCatalogState.GridRows / totalRows, 0.14f, 1f);
        float thumbH = MathF.Max(MathF.Round(26f * s), MathF.Round(track.Height * frac));
        float scrollFrac = Math.Clamp((float)scrollRow / maxScroll, 0f, 1f);
        float thumbY = track.Y + MathF.Round((track.Height - thumbH) * scrollFrac);
        return new RectangleF(track.X + MathF.Round(2f * s), thumbY, track.Width - MathF.Round(4f * s), thumbH);
    }

    internal static RectangleF GetHotbarDividerRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF hotbar0 = InventoryModalLayout.GetSlotRect(in layout, 0);
        float y = hotbar0.Y - MathF.Round(8f * s);
        float fullW = layout.ContentW + MathF.Round(BaseRightGutter * s);
        return new RectangleF(layout.ContentX, y, fullW, MathF.Max(2f, MathF.Round(2f * s)));
    }

    internal static RectangleF GetDestroySlotRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF hotbar0 = InventoryModalLayout.GetSlotRect(in layout, 0);
        float x = layout.ContentX + layout.ContentW + MathF.Round(BaseGutterGap * s);
        return new RectangleF(x, hotbar0.Y, hotbar0.Width, hotbar0.Height);
    }

    internal static RectangleF GetFooterHintRect(in PlayerModalLayout layout)
    {
        float s = layout.Scale;
        RectangleF last = GetGridSlotRect(in layout, CreativeCatalogState.VisibleSlots - 1);
        RectangleF divider = GetHotbarDividerRect(in layout);
        float y = last.Bottom + MathF.Round(4f * s);
        float h = MathF.Max(14f, divider.Y - y - MathF.Round(4f * s));
        return new RectangleF(layout.ContentX, y, layout.ContentW, h);
    }

    internal static bool ContainsCreativeModal(in PlayerModalLayout layout, Vector2 mousePos, int activeTab)
    {
        if (PlayerModalTabs.ContainsWindow(in layout, mousePos))
        {
            return true;
        }

        for (int t = 0; t < TabCount; t++)
        {
            if (GetTabRect(in layout, t, activeTab == t).Contains(mousePos))
            {
                return true;
            }
        }

        return false;
    }
}
