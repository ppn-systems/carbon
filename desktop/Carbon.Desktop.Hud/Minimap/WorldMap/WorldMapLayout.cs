// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>The canvas rectangles of the World Map window: the toolbar and the map under it, shared by drawing and input.</summary>
internal readonly struct WorldMapLayout
{
    public const int PinIconCount = 5;
    public const float LegendRowHeight = 16f;
    public const float StatusHeight = 26f;

    private const float LegendColumnWidth = 150f;

    private const float ToolSize = 28f;
    private const float ToolGap = 4f;
    private const float FilterWidth = 68f;

    public static int LegendRowCount => WorldMapLegend.RowCount;

    private static int LegendColumnRows => (LegendRowCount + 1) / 2;

    public readonly RectangleF Window;
    public readonly RectangleF CloseButton;

    public readonly RectangleF BrowseModeButton;
    public readonly RectangleF PinToolButton0;
    public readonly RectangleF PinToolButton1;
    public readonly RectangleF PinToolButton2;
    public readonly RectangleF PinToolButton3;
    public readonly RectangleF PinToolButton4;

    public readonly RectangleF CenterButton;
    public readonly RectangleF ZoomOutButton;
    public readonly RectangleF ZoomInButton;

    public readonly RectangleF FilterMonstersButton;
    public readonly RectangleF FilterLandmarksButton;
    public readonly RectangleF FilterPinsButton;

    public readonly RectangleF MapViewport;
    public readonly RectangleF MapStatusStrip;

    /// <summary>The legend toggle in the top-left corner of the map.</summary>
    public readonly RectangleF LegendButton;

    /// <summary>The legend card under the toggle.</summary>
    public readonly RectangleF LegendCard;

    private WorldMapLayout(int viewportWidth, int viewportHeight)
    {
        float winW = Math.Clamp(viewportWidth - 56f, 640f, 920f);
        float winH = Math.Clamp(viewportHeight - 56f, 440f, 576f);
        float winX = MathF.Floor((viewportWidth - winW) * 0.5f);
        float winY = MathF.Floor((viewportHeight - winH) * 0.5f);
        this.Window = new RectangleF(winX, winY, winW, winH);
        this.CloseButton = UiWindowFrame.CloseRect(in this.Window);

        float barY = winY + UiMetrics.WindowContentTop;
        float x = winX + UiMetrics.WindowInset;
        this.BrowseModeButton = new RectangleF(x, barY, 64f, ToolSize);
        x = this.BrowseModeButton.Right + UiMetrics.Space2;
        this.PinToolButton0 = new RectangleF(x, barY, ToolSize, ToolSize);
        this.PinToolButton1 = new RectangleF(x + (ToolSize + ToolGap), barY, ToolSize, ToolSize);
        this.PinToolButton2 = new RectangleF(x + ((ToolSize + ToolGap) * 2f), barY, ToolSize, ToolSize);
        this.PinToolButton3 = new RectangleF(x + ((ToolSize + ToolGap) * 3f), barY, ToolSize, ToolSize);
        this.PinToolButton4 = new RectangleF(x + ((ToolSize + ToolGap) * 4f), barY, ToolSize, ToolSize);

        float right = winX + winW - UiMetrics.WindowInset;
        this.FilterPinsButton = new RectangleF(right - FilterWidth, barY, FilterWidth, ToolSize);
        this.FilterLandmarksButton = new RectangleF(this.FilterPinsButton.X - ToolGap - FilterWidth, barY, FilterWidth, ToolSize);
        this.FilterMonstersButton = new RectangleF(this.FilterLandmarksButton.X - ToolGap - FilterWidth, barY, FilterWidth, ToolSize);
        this.ZoomInButton = new RectangleF(this.FilterMonstersButton.X - UiMetrics.Space3 - ToolSize, barY, ToolSize, ToolSize);
        this.ZoomOutButton = new RectangleF(this.ZoomInButton.X - ToolGap - ToolSize, barY, ToolSize, ToolSize);
        this.CenterButton = new RectangleF(this.ZoomOutButton.X - UiMetrics.Space2 - 72f, barY, 72f, ToolSize);

        float mapY = barY + ToolSize + UiMetrics.Space2;
        this.MapViewport = new RectangleF(winX + UiMetrics.WindowInset, mapY, winW - (UiMetrics.WindowInset * 2f), winY + winH - UiMetrics.WindowInset - mapY);
        this.MapStatusStrip = new RectangleF(this.MapViewport.X, this.MapViewport.Bottom - StatusHeight, this.MapViewport.Width, StatusHeight);
        this.LegendButton = new RectangleF(this.MapViewport.X + UiMetrics.Space2, this.MapViewport.Y + UiMetrics.Space2, 72f, UiChip.Height);
        this.LegendCard = new RectangleF(this.LegendButton.X, this.LegendButton.Bottom + ToolGap, LegendColumnWidth * 2f, 10f + (LegendColumnRows * LegendRowHeight));
    }

    /// <summary>Gets the centre of the glyph of legend entry <paramref name="row"/>; the card has two columns.</summary>
    public Vector2 GetLegendGlyphCenter(int row) =>
        new(
            this.LegendCard.X + 14f + (row / LegendColumnRows * LegendColumnWidth),
            this.LegendCard.Y + 5f + (row % LegendColumnRows * LegendRowHeight) + (LegendRowHeight * 0.5f));

    public static WorldMapLayout Compute(int viewportWidth, int viewportHeight) => new(viewportWidth, viewportHeight);

    public RectangleF GetPinToolButton(int index) => index switch
    {
        0 => this.PinToolButton0,
        1 => this.PinToolButton1,
        2 => this.PinToolButton2,
        3 => this.PinToolButton3,
        _ => this.PinToolButton4,
    };
}
