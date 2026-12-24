// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Deterministic canvas-space rectangles for the expanded World Map modal, shared between rendering and input hit-testing.
/// </summary>
internal readonly struct WorldMapLayout
{
    public const int PinIconCount = 5;
    public const float PinRowHeight = 32f;
    public const float PinRowGap = 4f;
    public const int LegendRowCount = 12;
    public const float LegendRowHeight = 17f;

    public readonly int VisiblePinRows;

    public readonly RectangleF Window;
    public readonly RectangleF TitleRect;
    public readonly RectangleF StatsRect;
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

    /// <summary>Gets the legend toggle in the top-left corner of the map.</summary>
    public readonly RectangleF LegendButton;

    /// <summary>Gets the legend card under the toggle.</summary>
    public readonly RectangleF LegendCard;

    public readonly RectangleF Sidebar;
    public readonly RectangleF InspectorCard;
    public readonly RectangleF NameInputBox;
    public readonly RectangleF InspectorIcon0;
    public readonly RectangleF InspectorIcon1;
    public readonly RectangleF InspectorIcon2;
    public readonly RectangleF InspectorIcon3;
    public readonly RectangleF InspectorIcon4;
    public readonly RectangleF TrackButton;
    public readonly RectangleF DeleteButton;

    public readonly RectangleF PinListCard;
    public readonly RectangleF PinListArea;

    private WorldMapLayout(int viewportWidth, int viewportHeight)
    {
        float winW = Math.Clamp(viewportWidth - 56f, 640f, 920f);
        float winH = Math.Clamp(viewportHeight - 56f, 440f, 576f);
        float winX = MathF.Floor((viewportWidth - winW) * 0.5f);
        float winY = MathF.Floor((viewportHeight - winH) * 0.5f);
        Window = new RectangleF(winX, winY, winW, winH);

        const float padX = 16f;
        const float topPad = 12f;
        CloseButton = UiWindowFrame.CloseRect(in Window);
        TitleRect = new RectangleF(winX + padX, winY + topPad, 220f, 24f);
        StatsRect = new RectangleF(winX + 236f, winY + topPad + 2f, winW - 288f, 20f);

        float barY = winY + 42f;
        const float toolSize = 28f;
        const float toolGap = 4f;
        float tx = winX + padX;
        BrowseModeButton = new RectangleF(tx, barY, 64f, toolSize);
        tx += 64f + 8f;
        PinToolButton0 = new RectangleF(tx, barY, toolSize, toolSize);
        PinToolButton1 = new RectangleF(tx + ((toolSize + toolGap) * 1f), barY, toolSize, toolSize);
        PinToolButton2 = new RectangleF(tx + ((toolSize + toolGap) * 2f), barY, toolSize, toolSize);
        PinToolButton3 = new RectangleF(tx + ((toolSize + toolGap) * 3f), barY, toolSize, toolSize);
        PinToolButton4 = new RectangleF(tx + ((toolSize + toolGap) * 4f), barY, toolSize, toolSize);

        float rightEnd = winX + winW - padX;
        const float filterW = 68f;
        FilterPinsButton = new RectangleF(rightEnd - filterW, barY, filterW, toolSize);
        FilterLandmarksButton = new RectangleF(rightEnd - (filterW * 2f) - 4f, barY, filterW, toolSize);
        FilterMonstersButton = new RectangleF(rightEnd - (filterW * 3f) - 8f, barY, filterW, toolSize);

        float navRight = FilterMonstersButton.X - 12f;
        ZoomInButton = new RectangleF(navRight - toolSize, barY, toolSize, toolSize);
        ZoomOutButton = new RectangleF(ZoomInButton.X - toolGap - toolSize, barY, toolSize, toolSize);
        CenterButton = new RectangleF(ZoomOutButton.X - 6f - 66f, barY, 66f, toolSize);

        float bodyY = barY + toolSize + 10f;
        float bodyH = winY + winH - bodyY - 14f;
        float sidebarW = Math.Clamp(winW * 0.28f, 224f, 256f);
        float mapW = winW - (padX * 2f) - sidebarW - 10f;

        MapViewport = new RectangleF(winX + padX, bodyY, mapW, bodyH);
        MapStatusStrip = new RectangleF(MapViewport.X + 4f, MapViewport.Bottom - 26f, MapViewport.Width - 8f, 22f);
        LegendButton = new RectangleF(MapViewport.X + 6f, MapViewport.Y + 6f, 72f, 22f);
        LegendCard = new RectangleF(MapViewport.X + 6f, LegendButton.Bottom + 4f, 150f, 10f + (LegendRowCount * LegendRowHeight));

        Sidebar = new RectangleF(MapViewport.Right + 10f, bodyY, sidebarW, bodyH);
        const float inspectorH = 166f;
        InspectorCard = new RectangleF(Sidebar.X, Sidebar.Y, Sidebar.Width, inspectorH);

        float inX = InspectorCard.X + 10f;
        float inW = InspectorCard.Width - 20f;
        NameInputBox = new RectangleF(inX, InspectorCard.Y + 46f, inW, 28f);

        float iconStep = (inW - (28f * 5f)) / 4f;
        float iconY = NameInputBox.Bottom + 8f;
        InspectorIcon0 = new RectangleF(inX, iconY, 28f, 28f);
        InspectorIcon1 = new RectangleF(inX + ((28f + iconStep) * 1f), iconY, 28f, 28f);
        InspectorIcon2 = new RectangleF(inX + ((28f + iconStep) * 2f), iconY, 28f, 28f);
        InspectorIcon3 = new RectangleF(inX + ((28f + iconStep) * 3f), iconY, 28f, 28f);
        InspectorIcon4 = new RectangleF(inX + ((28f + iconStep) * 4f), iconY, 28f, 28f);

        float btnY = iconY + 36f;
        float halfBtn = MathF.Floor((inW - 6f) * 0.5f);
        TrackButton = new RectangleF(inX, btnY, halfBtn, 28f);
        DeleteButton = new RectangleF(inX + halfBtn + 6f, btnY, inW - halfBtn - 6f, 28f);

        float listY = InspectorCard.Bottom + 8f;
        float listH = Sidebar.Bottom - listY;
        PinListCard = new RectangleF(Sidebar.X, listY, Sidebar.Width, listH);
        PinListArea = new RectangleF(PinListCard.X + 8f, PinListCard.Y + 26f, PinListCard.Width - 16f, PinListCard.Height - 32f);
        this.VisiblePinRows = Math.Max(1, (int)MathF.Floor((PinListArea.Height + PinRowGap) / (PinRowHeight + PinRowGap)));
    }

    /// <summary>Gets the centre of the glyph in legend row <paramref name="row"/>.</summary>
    public Vector2 GetLegendGlyphCenter(int row) =>
        new(LegendCard.X + 14f, LegendCard.Y + 5f + (row * LegendRowHeight) + (LegendRowHeight * 0.5f));

    public static WorldMapLayout Compute(int viewportWidth, int viewportHeight) =>
        new(viewportWidth, viewportHeight);

    public RectangleF GetPinToolButton(int index) => index switch
    {
        0 => PinToolButton0,
        1 => PinToolButton1,
        2 => PinToolButton2,
        3 => PinToolButton3,
        _ => PinToolButton4,
    };

    public RectangleF GetInspectorIconButton(int index) => index switch
    {
        0 => InspectorIcon0,
        1 => InspectorIcon1,
        2 => InspectorIcon2,
        3 => InspectorIcon3,
        _ => InspectorIcon4,
    };

    public RectangleF GetPinRowRect(int visibleIndex) =>
        new(PinListArea.X, PinListArea.Y + (visibleIndex * (PinRowHeight + PinRowGap)), PinListArea.Width, PinRowHeight);

    public RectangleF GetPinRowDeleteRect(int visibleIndex)
    {
        RectangleF row = this.GetPinRowRect(visibleIndex);
        return new RectangleF(row.Right - 24f, row.Y + 4f, 20f, 24f);
    }
}
