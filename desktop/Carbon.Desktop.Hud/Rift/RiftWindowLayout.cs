// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Rift;

/// <summary>Where the parts of the rift window are.</summary>
internal static class RiftWindowLayout
{
    public const float PanelW = 520f;
    public const float PanelH = 440f;

    /// <summary>Rows of the member list.</summary>
    public const int MemberRows = 5;

    private const float Margin = 20f;
    private const float ButtonW = 180f;
    private const float ButtonH = 36f;
    private const float ButtonGap = 16f;
    private const float StepW = 44f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    /// <summary>The lower-tier button of the keeper's view.</summary>
    public static RectangleF TierDown(in RectangleF panel) => new(panel.X + Margin, panel.Y + 120f, StepW, ButtonH);

    /// <summary>The higher-tier button of the keeper's view.</summary>
    public static RectangleF TierUp(in RectangleF panel) => new(panel.X + PanelW - Margin - StepW, panel.Y + 120f, StepW, ButtonH);

    public static RectangleF TierText(in RectangleF panel) => new(panel.X + Margin + StepW, panel.Y + 120f, PanelW - ((Margin + StepW) * 2f), ButtonH);

    /// <summary>The single button at the foot: open, or close the result.</summary>
    public static RectangleF Primary(in RectangleF panel) => new(panel.X + ((PanelW - ButtonW) * 0.5f), panel.Y + PanelH - 82f, ButtonW, ButtonH);

    public static RectangleF Agree(in RectangleF panel) =>
        new(panel.X + (PanelW * 0.5f) - ButtonW - (ButtonGap * 0.5f), panel.Y + PanelH - 82f, ButtonW, ButtonH);

    public static RectangleF Decline(in RectangleF panel) =>
        new(panel.X + (PanelW * 0.5f) + (ButtonGap * 0.5f), panel.Y + PanelH - 82f, ButtonW, ButtonH);

    /// <summary>The card of the first or second rule of an offer.</summary>
    public static RectangleF Rule(in RectangleF panel, int index) => new(panel.X + Margin, panel.Y + 80f + (index * 58f), PanelW - (Margin * 2f), 52f);

    public static RectangleF Member(in RectangleF panel, int index) => new(panel.X + Margin, panel.Y + 208f + (index * 28f), PanelW - (Margin * 2f), 24f);

    public static RectangleF Status(in RectangleF panel) => new(panel.X + Margin, panel.Y + PanelH - 34f, PanelW - (Margin * 2f), 24f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
