// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Responsive centered 2-column modal geometry for the Social hub (ADR-066).
/// Fits 1280x720 at 1:1 scale and scales proportionally when the canvas shrinks.
/// </summary>
internal static class SocialModalLayout
{
    public const float BaseWidth = 688f;
    public const float BaseHeight = 508f;
    public const float HeaderHeight = 44f;
    public const float TabBandHeight = 34f;
    public const float Padding = 14f;
    public const float Gutter = 12f;
    public const float LeftRatio = 0.56f;
    public const float RowHeight = 42f;
    public const float DirectoryRowHeight = 48f;
    public const float BannerHeight = 54f;

    /// <summary>
    /// Gets the list index of the drawn row under <paramref name="y"/>, or -1. A list draws
    /// <paramref name="visibleRows"/> whole rows from <paramref name="offset"/>; the strip under the last one is no row.
    /// </summary>
    public static int RowAt(float y, float listTop, float rowHeight, int offset, int visibleRows, int count)
    {
        int row = (int)MathF.Floor((y - listTop) / rowHeight);
        int index = offset + row;
        return row >= 0 && row < visibleRows && index < count ? index : -1;
    }

    public static RectangleF WindowRect(int viewportWidth, int viewportHeight)
    {
        float scale = Scale(viewportWidth, viewportHeight);
        float panelW = MathF.Round(BaseWidth * scale);
        float panelH = MathF.Round(BaseHeight * scale);
        float ox = MathF.Floor((viewportWidth - panelW) * 0.5f);
        float oy = MathF.Max(8f, MathF.Floor((viewportHeight - panelH) * 0.5f));
        return new RectangleF(ox, oy, panelW, panelH);
    }

    public static float Scale(int viewportWidth, int viewportHeight)
    {
        float fitW = viewportWidth > 0 ? MathF.Max(0.5f, (viewportWidth - 32f) / BaseWidth) : 1f;
        float fitH = viewportHeight > 0 ? MathF.Max(0.5f, (viewportHeight - 32f) / BaseHeight) : 1f;
        return Math.Clamp(MathF.Min(fitW, fitH), UiMetrics.CaptionScale, 1.0f);
    }

    public static bool ContainsPoint(Vector2 point, int viewportWidth, int viewportHeight) =>
        WindowRect(viewportWidth, viewportHeight).Contains(point);

    public static bool TryHitTestClose(Vector2 point, int viewportWidth, int viewportHeight) =>
        CloseRect(WindowRect(viewportWidth, viewportHeight), Scale(viewportWidth, viewportHeight)).Contains(point);

    public static RectangleF CloseRect(in RectangleF window, float scale) => UiWindowFrame.CloseRect(in window, scale);

    public static RectangleF TitleRect(in RectangleF window, float scale)
    {
        float pad = MathF.Round(Padding * scale);
        return new RectangleF(window.X + pad, window.Y + MathF.Round(6f * scale), window.Width - (pad * 2f) - MathF.Round(36f * scale), MathF.Round(28f * scale));
    }

    public static RectangleF TabRect(in RectangleF window, float scale, int index)
    {
        float pad = MathF.Round(Padding * scale);
        float gap = MathF.Round(6f * scale);
        float totalW = window.Width - (pad * 2f);
        float tabW = MathF.Floor((totalW - (gap * 3f)) * 0.25f);
        float x = window.X + pad + (index * (tabW + gap));
        float y = window.Y + MathF.Round(HeaderHeight * scale);
        return new RectangleF(x, y, tabW, MathF.Round(28f * scale));
    }

    public static RectangleF ContentRect(in RectangleF window, float scale)
    {
        float pad = MathF.Round(Padding * scale);
        float top = window.Y + MathF.Round((HeaderHeight + TabBandHeight) * scale);
        return new RectangleF(window.X + pad, top, window.Width - (pad * 2f), window.Bottom - pad - top);
    }

    public static void SplitColumns(in RectangleF area, float scale, out RectangleF left, out RectangleF right)
    {
        float gutter = MathF.Round(Gutter * scale);
        float leftW = MathF.Floor((area.Width - gutter) * LeftRatio);
        left = new RectangleF(area.X, area.Y, leftW, area.Height);
        right = new RectangleF(left.Right + gutter, area.Y, area.Right - (left.Right + gutter), area.Height);
    }

    public static RectangleF ScrollbarTrackRect(in RectangleF listRect, float scale)
    {
        float w = MathF.Round(6f * scale);
        return new RectangleF(listRect.Right - w - 2f, listRect.Y + 2f, w, listRect.Height - 4f);
    }
}
