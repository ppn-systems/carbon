// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Pets;

/// <summary>The rectangles of the pet window: six stable rows on the left, the chosen pet and its buttons on the right.</summary>
internal static class PetWindowLayout
{
    public const int Rows = 6;
    public const float Width = 580f;
    public const float Height = 418f;

    private const float RowHeight = 56f;
    private const float RowGap = 4f;
    private const float ListWidth = 236f;
    private const float Top = UiMetrics.WindowContentTop;
    private const float Margin = UiMetrics.WindowInset;

    public static RectangleF Window(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - Width) * 0.5f), MathF.Round((viewportHeight - Height) * 0.5f), Width, Height);

    public static RectangleF Close(int viewportWidth, int viewportHeight)
    {
        RectangleF window = Window(viewportWidth, viewportHeight);
        return UiWindowFrame.CloseRect(in window);
    }

    public static RectangleF Row(int viewportWidth, int viewportHeight, int index)
    {
        RectangleF window = Window(viewportWidth, viewportHeight);
        return new RectangleF(window.X + Margin, window.Y + Top + (index * (RowHeight + RowGap)), ListWidth, RowHeight);
    }

    public static RectangleF Detail(int viewportWidth, int viewportHeight)
    {
        RectangleF window = Window(viewportWidth, viewportHeight);
        float x = window.X + Margin + ListWidth + UiMetrics.WindowCardGap;
        return new RectangleF(x, window.Y + Top, window.Right - Margin - x, (Rows * (RowHeight + RowGap)) - RowGap);
    }

    /// <summary>Gets button 0 (summon or dismiss), 1 (feed) or 2 (release).</summary>
    public static RectangleF Button(int viewportWidth, int viewportHeight, int index)
    {
        RectangleF detail = Detail(viewportWidth, viewportHeight);
        float y = detail.Bottom - 42f - ((2 - index) * 36f);
        return new RectangleF(detail.X + 12f, y, detail.Width - 24f, 30f);
    }

    public static bool Contains(Vector2 point, int viewportWidth, int viewportHeight) => Window(viewportWidth, viewportHeight).Contains(point);
}
