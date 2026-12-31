// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>Where the parts of an inn's board are (ADR-212 D5): a narrow panel with one card for each way it tells.</summary>
internal static class InnBoardLayout
{
    public const float PanelW = 340f;
    public const float CardH = 48f;
    public const float Arrow = 32f;

    /// <summary>The village and the cave mouth.</summary>
    public const int Cards = 2;

    private const float CardGap = 6f;
    private const float Top = 48f;
    private const float Inset = 12f;

    public const float PanelH = Top + (Cards * CardH) + ((Cards - 1) * CardGap) + Inset;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Card(in RectangleF panel, int index) =>
        new(panel.X + Inset, panel.Y + Top + (index * (CardH + CardGap)), PanelW - (Inset * 2f), CardH);
}
