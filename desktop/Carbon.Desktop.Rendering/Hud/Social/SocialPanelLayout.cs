// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud.Social;

/// <summary>
/// Where the Social panel's parts sit (ADR-060): a compact card left of the right HUD column (minimap, clock, status
/// effects) and below the target frame, so it covers none of them.
/// </summary>
internal static class SocialPanelLayout
{
    internal const float Width = 232f;
    internal const float Height = 300f;
    internal const float Top = 100f;
    internal const float Pad = 8f;
    internal const float TabHeight = 22f;
    internal const float RowHeight = 22f;
    internal const float FooterHeight = 26f;
    internal const float HeaderHeight = 24f;
    internal const float MenuWidth = 128f;
    internal const float MenuItemHeight = 20f;

    internal static RectangleF GetPanelRect(int viewportWidth, int viewportHeight)
    {
        float right = viewportWidth - HudLayout.EdgeMargin - HudLayout.ColumnWidth - HudLayout.Gap - 8f;
        float x = MathF.Max(HudLayout.EdgeMargin, right - Width);
        float height = MathF.Min(Height, MathF.Max(160f, viewportHeight - Top - 140f));
        return new RectangleF(MathF.Floor(x), Top, Width, height);
    }

    internal static RectangleF GetTabRect(in RectangleF panel, SocialTab tab)
    {
        float w = (panel.Width - (Pad * 2f) - TabHeight - 4f) * 0.5f;
        return new RectangleF(panel.X + Pad + ((int)tab * (w + 2f)), panel.Y + Pad, w, TabHeight);
    }

    internal static RectangleF GetCloseRect(in RectangleF panel) =>
        new(panel.Right - Pad - TabHeight, panel.Y + Pad, TabHeight, TabHeight);

    /// <summary>The guild header line (guild tab, in a guild).</summary>
    internal static RectangleF GetHeaderRect(in RectangleF panel) =>
        new(panel.X + Pad, panel.Y + Pad + TabHeight + 4f, panel.Width - (Pad * 2f), HeaderHeight);

    internal static RectangleF GetListRect(in RectangleF panel, bool withHeader)
    {
        float top = panel.Y + Pad + TabHeight + 4f + (withHeader ? HeaderHeight : 0f);
        float bottom = panel.Bottom - Pad - FooterHeight - 4f;
        return new RectangleF(panel.X + Pad, top, panel.Width - (Pad * 2f), MathF.Max(RowHeight, bottom - top));
    }

    internal static int VisibleRows(in RectangleF list) => Math.Max(1, (int)(list.Height / RowHeight));

    internal static RectangleF GetRowRect(in RectangleF list, int visibleIndex) =>
        new(list.X, list.Y + (visibleIndex * RowHeight), list.Width, RowHeight - 2f);

    /// <summary>One of two footer buttons (index 0 left, 1 right), or the full-width button when <paramref name="count"/> is 1.</summary>
    internal static RectangleF GetFooterButtonRect(in RectangleF panel, int index, int count)
    {
        float y = panel.Bottom - Pad - FooterHeight;
        float full = panel.Width - (Pad * 2f);
        if (count <= 1)
        {
            return new RectangleF(panel.X + Pad, y, full, FooterHeight);
        }

        float w = (full - 6f) * 0.5f;
        return new RectangleF(panel.X + Pad + (index * (w + 6f)), y, w, FooterHeight);
    }

    internal static RectangleF GetMenuRect(System.Numerics.Vector2 anchor, int items, int viewportWidth, int viewportHeight)
    {
        float height = (items * MenuItemHeight) + 4f;
        float x = MathF.Min(anchor.X, viewportWidth - MenuWidth - 4f);
        float y = MathF.Min(anchor.Y, viewportHeight - height - 4f);
        return new RectangleF(x, y, MenuWidth, height);
    }
}
