// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>
/// Where the Social panel's parts sit (ADR-060): a clean dark-fantasy card left of the right HUD column
/// (minimap, clock, status effects) and below the target frame, so it covers none of them.
/// </summary>
internal static class SocialPanelLayout
{
    internal const float Width = 296f;
    internal const float Height = 364f;
    internal const float Top = 100f;
    internal const float Pad = 12f;
    internal const float TabHeight = 28f;
    internal const float RowHeight = 30f;
    internal const float FooterHeight = 32f;
    internal const float HeaderHeight = 48f;
    internal const float MenuWidth = 148f;
    internal const float MenuItemHeight = 24f;

    internal static RectangleF GetPanelRect(int viewportWidth, int viewportHeight)
    {
        float right = viewportWidth - HudLayout.EdgeMargin - HudLayout.ColumnWidth - HudLayout.Gap - 8f;
        float x = MathF.Max(HudLayout.EdgeMargin, right - Width);
        float height = MathF.Min(Height, MathF.Max(180f, viewportHeight - Top - 130f));
        return new RectangleF(MathF.Floor(x), Top, Width, height);
    }

    internal static RectangleF GetTabRect(in RectangleF panel, SocialTab tab)
    {
        float w = (panel.Width - (Pad * 2f) - TabHeight - 6f) * 0.5f;
        return new RectangleF(panel.X + Pad + ((int)tab * (w + 3f)), panel.Y + Pad, w, TabHeight);
    }

    internal static RectangleF GetCloseRect(in RectangleF panel) =>
        new(panel.Right - Pad - TabHeight, panel.Y + Pad, TabHeight, TabHeight);

    /// <summary>The guild banner card rectangle (guild tab, in a guild).</summary>
    internal static RectangleF GetHeaderRect(in RectangleF panel) =>
        new(panel.X + Pad, panel.Y + Pad + TabHeight + 8f, panel.Width - (Pad * 2f), HeaderHeight);

    internal static RectangleF GetListRect(in RectangleF panel, bool withHeader)
    {
        float top = panel.Y + Pad + TabHeight + 8f + (withHeader ? HeaderHeight + 6f : 0f);
        float bottom = panel.Bottom - Pad - FooterHeight - 8f;
        return new RectangleF(panel.X + Pad, top, panel.Width - (Pad * 2f), MathF.Max(RowHeight, bottom - top));
    }

    internal static RectangleF GetScrollbarTrackRect(in RectangleF list) =>
        new(list.Right - 5f, list.Y + 4f, 3f, MathF.Max(0f, list.Height - 8f));

    internal static int VisibleRows(in RectangleF list) => Math.Max(1, (int)((list.Height - 6f) / RowHeight));

    internal static RectangleF GetRowRect(in RectangleF list, int visibleIndex) =>
        new(list.X + 4f, list.Y + 4f + (visibleIndex * RowHeight), MathF.Max(0f, list.Width - 12f), RowHeight - 4f);

    /// <summary>Quick-add friend button on the left of the Friends tab footer.</summary>
    internal static RectangleF GetFriendsAddButtonRect(in RectangleF panel)
    {
        float y = panel.Bottom - Pad - FooterHeight;
        float full = panel.Width - (Pad * 2f);
        return new RectangleF(panel.X + Pad, y, MathF.Floor(full * 0.62f), FooterHeight);
    }

    /// <summary>One of two footer buttons (index 0 left, 1 right), or the full-width button when <paramref name="count"/> is 1.</summary>
    internal static RectangleF GetFooterButtonRect(in RectangleF panel, int index, int count)
    {
        float y = panel.Bottom - Pad - FooterHeight;
        float full = panel.Width - (Pad * 2f);
        if (count <= 1)
        {
            return new RectangleF(panel.X + Pad, y, full, FooterHeight);
        }

        float w = (full - 8f) * 0.5f;
        return new RectangleF(panel.X + Pad + (index * (w + 8f)), y, w, FooterHeight);
    }

    internal static RectangleF GetMenuRect(Vector2 anchor, int items, int viewportWidth, int viewportHeight)
    {
        float height = (items * MenuItemHeight) + 4f;
        float x = MathF.Min(anchor.X, viewportWidth - MenuWidth - 4f);
        float y = MathF.Min(anchor.Y, viewportHeight - height - 4f);
        return new RectangleF(x, y, MenuWidth, height);
    }
}
