// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>Where the parts of the quest book are.</summary>
internal static class QuestWindowLayout
{
    public const float PanelW = 520f;
    public const float PanelH = 420f;

    private const float Margin = 20f;
    private const float ButtonH = 36f;
    private const float ButtonGap = 10f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    /// <summary>The card that holds the current quest.</summary>
    public static RectangleF Card(in RectangleF panel) => new(panel.X + Margin, panel.Y + 74f, PanelW - (Margin * 2f), PanelH - 138f);

    /// <summary>Accept or turn in.</summary>
    public static RectangleF Primary(in RectangleF panel) => new(panel.X + Margin, panel.Y + PanelH - ButtonH - 16f, (PanelW - (Margin * 2f) - ButtonGap) * 0.5f, ButtonH);

    /// <summary>Show or hide the tracker.</summary>
    public static RectangleF Track(in RectangleF panel)
    {
        RectangleF primary = Primary(in panel);
        return new RectangleF(primary.X + primary.Width + ButtonGap, primary.Y, primary.Width, primary.Height);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
