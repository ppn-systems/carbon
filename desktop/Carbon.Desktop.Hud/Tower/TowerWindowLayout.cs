// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Tower;

/// <summary>Where the parts of the tower window are.</summary>
internal static class TowerWindowLayout
{
    public const float PanelW = 520f;
    public const float PanelH = 470f;

    private const float Margin = 20f;
    private const float StartY = 96f;
    private const float StartH = 34f;
    private const float StartGap = 8f;
    private const float RowY = 150f;
    private const float RowH = 48f;
    private const float ClaimW = 104f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    /// <summary>The button that starts a run at floor <c>1 + 5 * index</c>.</summary>
    public static RectangleF Start(in RectangleF panel, int index)
    {
        float width = (PanelW - (Margin * 2f) - (StartGap * (TowerRules.MilestoneCount - 1))) / TowerRules.MilestoneCount;
        return new RectangleF(panel.X + Margin + (index * (width + StartGap)), panel.Y + StartY, width, StartH);
    }

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + Margin, panel.Y + RowY + (index * RowH), PanelW - (Margin * 2f), RowH - 6f);

    public static RectangleF Claim(in RectangleF row) => new(row.X + row.Width - ClaimW - 6f, row.Y + 6f, ClaimW, row.Height - 12f);

    public static RectangleF Status(in RectangleF panel) => new(panel.X + Margin, panel.Y + PanelH - 34f, PanelW - (Margin * 2f), 24f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
