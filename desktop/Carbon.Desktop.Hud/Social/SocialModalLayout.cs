// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social;

/// <summary>Where the social window, its title, its tabs and its content stand.</summary>
internal static class SocialModalLayout
{
    public const float BaseWidth = 688f;
    public const float BaseHeight = 508f;
    public const float LeftRatio = 0.56f;

    public static RectangleF WindowRect(int viewportWidth, int viewportHeight) => new(
        MathF.Floor((viewportWidth - BaseWidth) * 0.5f),
        MathF.Max(8f, MathF.Floor((viewportHeight - BaseHeight) * 0.5f)),
        BaseWidth,
        BaseHeight);

    public static bool ContainsPoint(Vector2 point, int viewportWidth, int viewportHeight) =>
        WindowRect(viewportWidth, viewportHeight).Contains(point);

    public static bool TryHitTestClose(Vector2 point, int viewportWidth, int viewportHeight) =>
        CloseRect(WindowRect(viewportWidth, viewportHeight)).Contains(point);

    public static RectangleF CloseRect(in RectangleF window) => UiWindowFrame.CloseRect(in window);

    public static RectangleF TitleRect(in RectangleF window) =>
        new(window.X + UiMetrics.WindowInset, window.Y + 6f, window.Width - (UiMetrics.WindowInset * 2f) - 36f, 28f);

    public static RectangleF TabStrip(in RectangleF window) => new(
        window.X + UiMetrics.WindowInset,
        window.Y + UiMetrics.WindowContentTop,
        window.Width - (UiMetrics.WindowInset * 2f),
        UiTabStrip.Height);

    public static RectangleF TabRect(in RectangleF window, SocialTab tab) => UiTabStrip.TabRect(TabStrip(in window), (int)tab, TabCount);

    public const int TabCount = 4;

    public static RectangleF ContentRect(in RectangleF window)
    {
        float top = TabStrip(in window).Bottom + UiMetrics.WindowCardGap;
        return new RectangleF(
            window.X + UiMetrics.WindowInset,
            top,
            window.Width - (UiMetrics.WindowInset * 2f),
            window.Bottom - UiMetrics.WindowInset - top);
    }

    public static void SplitColumns(in RectangleF area, out RectangleF left, out RectangleF right)
    {
        float leftWidth = MathF.Floor((area.Width - UiMetrics.WindowCardGap) * LeftRatio);
        left = new RectangleF(area.X, area.Y, leftWidth, area.Height);
        right = new RectangleF(left.Right + UiMetrics.WindowCardGap, area.Y, area.Right - left.Right - UiMetrics.WindowCardGap, area.Height);
    }

    public static RectangleF Inner(in RectangleF card) => new(
        card.X + UiMetrics.CardInset,
        card.Y + UiMetrics.CardInset,
        card.Width - (UiMetrics.CardInset * 2f),
        card.Height - (UiMetrics.CardInset * 2f));
}
