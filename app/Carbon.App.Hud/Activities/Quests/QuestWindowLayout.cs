// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>Where the quest book draws and hit-tests: the list of quests on the left, the letter of the chosen one on the right.</summary>
internal static class QuestWindowLayout
{
    public const float PanelW = 720f;
    public const float PanelH = 560f;
    public const float ListW = 240f;
    public const float CaptionH = 20f;
    public const float RowH = 24f;
    public const float RowPitch = 26f;
    public const float PortraitSide = 64f;
    public const float ButtonH = 32f;

    public const float StageH = 156f;
    public const float TitleH = 24f;
    public const float BylineH = 18f;
    public const float OptionH = 128f;

    private const float ReplayW = 168f;

    private const float PrimaryW = 150f;
    private const float SkipW = 112f;
    private const float TrackW = 108f;
    private const float QuietH = 20f;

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

    /// <summary>The stage across the head of the letter.</summary>
    public static RectangleF Stage(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Y + UiMetrics.Space2, card.Width - (UiMetrics.CardInset * 2f), StageH);
    }

    public static RectangleF Portrait(in RectangleF panel)
    {
        RectangleF stage = Stage(in panel);
        return new RectangleF(stage.X, stage.Bottom + UiMetrics.Space3, PortraitSide, PortraitSide);
    }

    /// <summary>The column of the title and the words: beside the portrait when someone speaks, else the whole card.</summary>
    public static RectangleF Words(in RectangleF panel, bool speaker)
    {
        RectangleF stage = Stage(in panel);
        float left = stage.X + (speaker ? PortraitSide + UiMetrics.Space3 : 0f);
        float top = stage.Bottom + UiMetrics.Space2;
        return new RectangleF(left, top, stage.Right - left, Goal(in panel).Y - UiMetrics.Space1 - top);
    }

    /// <summary>The words that scroll, under the title and, where there is one, the byline.</summary>
    public static RectangleF Body(in RectangleF panel, bool speaker, bool byline = true)
    {
        RectangleF words = Words(in panel, speaker);
        float top = words.Y + TitleH + (byline ? BylineH : 0f);
        return new RectangleF(words.X, top, words.Width, words.Bottom - top);
    }

    /// <summary>The button that reads a finished quest's scene again.</summary>
    public static RectangleF Replay(in RectangleF panel)
    {
        RectangleF quiet = Quiet(in panel);
        return new RectangleF(quiet.X, quiet.Y, ReplayW, quiet.Height);
    }

    /// <summary>The portrait beside a question, at the head of the card.</summary>
    public static RectangleF AskPortrait(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Y + UiMetrics.Space3, PortraitSide, PortraitSide);
    }

    /// <summary>The question: who asks and what.</summary>
    public static RectangleF Ask(in RectangleF panel)
    {
        RectangleF portrait = AskPortrait(in panel);
        float left = portrait.Right + UiMetrics.Space3;
        float right = Card(in panel).Right - UiMetrics.CardInset;
        return new RectangleF(left, portrait.Y, right - left, Option(in panel, 0).Y - UiMetrics.Space2 - portrait.Y);
    }

    /// <summary>One of the two options of a question, 0 or 1.</summary>
    public static RectangleF Option(in RectangleF panel, int option)
    {
        RectangleF card = Card(in panel);
        float top = card.Y + 124f + (option * (OptionH + UiMetrics.Space2));
        return new RectangleF(card.X + UiMetrics.CardInset, top, card.Width - (UiMetrics.CardInset * 2f), OptionH);
    }

    /// <summary>The goal line; its gauge lies under it.</summary>
    public static RectangleF Goal(in RectangleF panel)
    {
        RectangleF reward = RewardCaption(in panel);
        return new RectangleF(reward.X, reward.Y - 30f, Stage(in panel).Width, 18f);
    }

    public static RectangleF Gauge(in RectangleF panel)
    {
        RectangleF goal = Goal(in panel);
        return new RectangleF(goal.X, goal.Bottom + UiMetrics.Space1, goal.Width, UiGauge.Thin);
    }

    public static RectangleF RewardCaption(in RectangleF panel)
    {
        RectangleF cells = RewardCells(in panel);
        return new RectangleF(cells.X, cells.Y - 16f, cells.Width, 14f);
    }

    /// <summary>The line of reward cells, followed by the money and the experience, left of the button.</summary>
    public static RectangleF RewardCells(in RectangleF panel)
    {
        RectangleF quiet = Quiet(in panel);
        float left = Stage(in panel).X;
        return new RectangleF(left, quiet.Y - 6f - ItemCell.Large, Primary(in panel).X - UiMetrics.Space2 - left, ItemCell.Large);
    }

    /// <summary>The one quiet line at the foot: following, why the button is off, and skipping.</summary>
    public static RectangleF Quiet(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        return new RectangleF(card.X + UiMetrics.CardInset, card.Bottom - UiMetrics.Space2 - QuietH, card.Width - (UiMetrics.CardInset * 2f), QuietH);
    }

    public static RectangleF Track(in RectangleF panel)
    {
        RectangleF quiet = Quiet(in panel);
        return new RectangleF(quiet.X, quiet.Y, TrackW, quiet.Height);
    }

    public static RectangleF Primary(in RectangleF panel)
    {
        RectangleF card = Card(in panel);
        float row = Quiet(in panel).Y - 6f - ItemCell.Large;
        return new RectangleF(card.Right - UiMetrics.CardInset - PrimaryW, row + ((ItemCell.Large - ButtonH) * 0.5f), PrimaryW, ButtonH);
    }

    public static RectangleF Skip(in RectangleF panel)
    {
        RectangleF quiet = Quiet(in panel);
        return new RectangleF(quiet.Right - SkipW, quiet.Y, SkipW, quiet.Height);
    }

    /// <summary>The room between following and skipping for the reason the button cannot be used yet.</summary>
    public static RectangleF Reason(in RectangleF panel, bool canSkip)
    {
        RectangleF quiet = Quiet(in panel);
        float left = Track(in panel).Right + UiMetrics.Space2;
        float right = canSkip ? Skip(in panel).X - UiMetrics.Space2 : quiet.Right;
        return new RectangleF(left, quiet.Y, right - left, quiet.Height);
    }

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
