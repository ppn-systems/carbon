// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>Where the quest book draws and hit-tests: the list of quests on the left, the letter of the chosen one on the right.</summary>
internal static class QuestWindowLayout
{
    public const float PanelW = 720f;
    public const float PanelH = 480f;
    public const float ListW = 240f;
    public const float CaptionH = 20f;
    public const float RowH = 24f;
    public const float RowPitch = 26f;
    public const float PortraitSide = 64f;
    public const float ButtonH = 32f;

    private const float PrimaryW = 150f;
    private const float SkipW = 130f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    /// <summary>The caption line above the list, "Quests" and how many are done.</summary>
    public static RectangleF ListCaption(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + UiMetrics.WindowContentTop, ListW, CaptionH);

    /// <summary>The rows of the list, without its scroll bar.</summary>
    public static RectangleF List(in RectangleF panel)
    {
        float top = panel.Y + UiMetrics.WindowContentTop + CaptionH + UiMetrics.Space1;
        return new RectangleF(
            panel.X + UiMetrics.WindowInset,
            top,
            ListW - UiScrollBar.Width - UiMetrics.Space1,
            panel.Bottom - UiMetrics.WindowInset - top);
    }

    public static RectangleF ScrollTrack(in RectangleF panel)
    {
        RectangleF list = List(in panel);
        return new RectangleF(panel.X + UiMetrics.WindowInset + ListW - UiScrollBar.Width, list.Y, UiScrollBar.Width, list.Height);
    }

    /// <summary>The card that holds the letter.</summary>
    public static RectangleF Card(in RectangleF panel)
    {
        float left = panel.X + UiMetrics.WindowInset + ListW + UiMetrics.WindowCardGap;
        float top = panel.Y + UiMetrics.WindowContentTop;
        return new RectangleF(left, top, panel.Right - UiMetrics.WindowInset - left, panel.Bottom - UiMetrics.WindowInset - top);
    }

    public static RectangleF Portrait(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Y + UiMetrics.CardInset, PortraitSide, PortraitSide);
    }

    /// <summary>The column of the title and the words: beside the portrait when someone speaks, else the whole card.</summary>
    public static RectangleF Words(in RectangleF panel, bool speaker)
    {
        RectangleF card = Card(in panel);
        float left = card.X + UiMetrics.CardInset + (speaker ? PortraitSide + UiMetrics.Space3 : 0f);
        float top = card.Y + UiMetrics.CardInset;
        return new RectangleF(left, top, card.Right - UiMetrics.CardInset - left, Goal(in panel).Y - UiMetrics.Space2 - top);
    }

    /// <summary>The goal line; its gauge lies under it.</summary>
    public static RectangleF Goal(in RectangleF panel)
    {
        RectangleF reward = RewardCaption(in panel);
        return new RectangleF(reward.X, reward.Y - 36f, reward.Width, 18f);
    }

    public static RectangleF Gauge(in RectangleF panel)
    {
        RectangleF goal = Goal(in panel);
        return new RectangleF(goal.X, goal.Bottom + UiMetrics.Space1, goal.Width, UiGauge.Thin);
    }

    public static RectangleF RewardCaption(in RectangleF panel)
    {
        RectangleF cells = RewardCells(in panel);
        return new RectangleF(cells.X, cells.Y - 18f, cells.Width, 16f);
    }

    /// <summary>The line of reward cells, followed by the money and the experience.</summary>
    public static RectangleF RewardCells(in RectangleF panel)
    {
        RectangleF track = Track(in panel);
        return new RectangleF(track.X, track.Y - UiMetrics.Space2 - 44f, Card(in panel).Width - (UiMetrics.CardInset * 2f), 44f);
    }

    public static RectangleF Track(in RectangleF panel)
    {
        RectangleF primary = Primary(in panel);
        return new RectangleF(primary.X, primary.Y - UiMetrics.Space2 - 20f, PrimaryW, 20f);
    }

    public static RectangleF Primary(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Bottom - UiMetrics.CardInset - ButtonH, PrimaryW, ButtonH);
    }

    public static RectangleF Skip(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        RectangleF primary = Primary(in panel);
        return new RectangleF(card.Right - UiMetrics.CardInset - SkipW, primary.Y, SkipW, ButtonH);
    }

    /// <summary>The room beside the main button for the reason it cannot be used yet.</summary>
    public static RectangleF Reason(in RectangleF panel, bool canSkip)
    {
        RectangleF card = Card(in panel);
        RectangleF primary = Primary(in panel);
        float right = canSkip ? Skip(in panel).X - UiMetrics.Space2 : card.Right - UiMetrics.CardInset;
        return new RectangleF(primary.Right + UiMetrics.Space3, primary.Y, right - primary.Right - UiMetrics.Space3, primary.Height);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
