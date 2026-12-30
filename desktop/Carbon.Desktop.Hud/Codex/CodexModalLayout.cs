// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>The frame of the codex window: its tabs and the two panes every page is laid out in.</summary>
internal readonly struct CodexModalLayout
{
    public const float Width = 940f;
    public const float Height = 590f;
    public const float LeftWidth = 360f;
    public const int Tabs = 4;

    private CodexModalLayout(float x, float y, float width, float height)
    {
        this.Window = new RectangleF(x, y, width, height);
        RectangleF window = this.Window;
        this.CloseButton = UiWindowFrame.CloseRect(in window);
        this.TabStrip = new RectangleF(x + UiMetrics.WindowInset, y + UiMetrics.WindowContentTop, width - (UiMetrics.WindowInset * 2f), UiTabStrip.Height);
        float top = this.TabStrip.Bottom + UiMetrics.WindowCardGap;
        float bodyHeight = window.Bottom - UiMetrics.WindowInset - top;
        this.LeftPane = new RectangleF(x + UiMetrics.WindowInset, top, LeftWidth, bodyHeight);
        float right = this.LeftPane.Right + UiMetrics.WindowCardGap;
        this.RightPane = new RectangleF(right, top, window.Right - UiMetrics.WindowInset - right, bodyHeight);
    }

    public RectangleF Window { get; }

    public RectangleF CloseButton { get; }

    public RectangleF TabStrip { get; }

    public RectangleF LeftPane { get; }

    public RectangleF RightPane { get; }

    public static CodexModalLayout Compute(int viewportWidth, int viewportHeight)
    {
        // A small canvas gives the lists fewer rows; nothing is scaled down.
        float width = MathF.Min(Width, viewportWidth - (UiMetrics.WindowInset * 2f));
        float height = MathF.Min(Height, viewportHeight - (UiMetrics.WindowInset * 2f));
        return new CodexModalLayout(MathF.Floor((viewportWidth - width) * 0.5f), MathF.Floor((viewportHeight - height) * 0.5f), width, height);
    }

    public static bool Contains(Vector2 point, int viewportWidth, int viewportHeight) =>
        Compute(viewportWidth, viewportHeight).Window.Contains(point);

    public static bool HitClose(Vector2 point, int viewportWidth, int viewportHeight) =>
        Compute(viewportWidth, viewportHeight).CloseButton.Contains(point);

    public RectangleF TabRect(CodexModalTab tab) => UiTabStrip.TabRect(this.TabStrip, (int)tab, Tabs);
}
