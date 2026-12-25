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

    /// <summary>Accept or turn in. A quest that can be skipped makes room for a third button.</summary>
    public static RectangleF Primary(in RectangleF panel, bool canSkip) => Button(in panel, 0, canSkip);

    /// <summary>Show or hide the tracker.</summary>
    public static RectangleF Track(in RectangleF panel, bool canSkip) => Button(in panel, 1, canSkip);

    /// <summary>Pass over a quest that needs other players; only drawn when it can be.</summary>
    public static RectangleF Skip(in RectangleF panel) => Button(in panel, 2, canSkip: true);

    private static RectangleF Button(in RectangleF panel, int index, bool canSkip)
    {
        int buttons = canSkip ? 3 : 2;
        float width = (PanelW - (Margin * 2f) - (ButtonGap * (buttons - 1))) / buttons;
        return new RectangleF(panel.X + Margin + ((width + ButtonGap) * index), panel.Y + PanelH - ButtonH - 16f, width, ButtonH);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
