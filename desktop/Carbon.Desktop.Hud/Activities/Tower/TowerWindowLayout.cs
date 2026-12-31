// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Tower;

namespace Carbon.Desktop.Hud.Activities.Tower;

/// <summary>Where the parts of the tower window are.</summary>
internal static class TowerWindowLayout
{
    public const float PanelW = 520f;
    public const float PanelH = 412f;

    private const float StartY = 86f;
    private const float StartH = 30f;
    private const float RowY = 128f;
    private const float RowH = 44f;
    private const float RowPitch = 48f;
    private const float ClaimW = 104f;
    private const float ClaimH = 28f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Start(in RectangleF panel, int index)
    {
        float width = (PanelW - (UiMetrics.WindowInset * 2f) - (UiMetrics.WindowCardGap * (TowerRules.MilestoneCount - 1))) / TowerRules.MilestoneCount;
        return new RectangleF(panel.X + UiMetrics.WindowInset + (index * (width + UiMetrics.WindowCardGap)), panel.Y + StartY, width, StartH);
    }

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + RowY + (index * RowPitch), PanelW - (UiMetrics.WindowInset * 2f), RowH);

    public static RectangleF Claim(in RectangleF row) => new(row.Right - ClaimW - UiMetrics.Space2, row.Y + ((row.Height - ClaimH) * 0.5f), ClaimW, ClaimH);

    /// <summary>The line of a row's reward cells and money, between the floor and the claim button.</summary>
    public static RectangleF Reward(in RectangleF row)
    {
        float left = row.X + 120f;
        return new RectangleF(left, row.Y, Claim(in row).X - UiMetrics.Space2 - left, row.Height);
    }

    public static RectangleF Status(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Bottom - UiMetrics.WindowInset - 18f, PanelW - (UiMetrics.WindowInset * 2f), 18f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
