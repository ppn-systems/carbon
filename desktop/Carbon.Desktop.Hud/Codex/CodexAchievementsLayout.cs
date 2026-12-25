// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Where the achievements tab draws and is hit.</summary>
internal readonly record struct CodexAchievementsLayout(CodexModalLayout Modal)
{
    public const float RowHeight = 48f;
    public const float RowPitch = 51f;
    public const float GroupHeight = 44f;
    public const float UseWidth = 130f;
    public const float UseHeight = 26f;
    public const float ClearHeight = 32f;

    /// <summary>The room at the left of a row for the tick of an earned achievement.</summary>
    public const float TickWidth = 28f;

    public RectangleF GroupRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        return new RectangleF(
            pane.X + UiMetrics.CardInset, pane.Y + UiMetrics.CardInset + (index * (GroupHeight + UiMetrics.Space1)),
            pane.Width - (UiMetrics.CardInset * 2f), GroupHeight);
    }

    public RectangleF ClearTitleRect
    {
        get
        {
            RectangleF pane = this.Modal.LeftPane;
            return new RectangleF(
                pane.X + UiMetrics.CardInset, pane.Bottom - UiMetrics.CardInset - ClearHeight,
                pane.Width - (UiMetrics.CardInset * 2f), ClearHeight);
        }
    }

    public RectangleF ListBounds
    {
        get
        {
            RectangleF pane = this.Modal.RightPane;
            return new RectangleF(
                pane.X + UiMetrics.CardInset,
                pane.Y + UiMetrics.CardInset,
                pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                pane.Height - (UiMetrics.CardInset * 2f));
        }
    }

    public RectangleF Track => new(
        this.Modal.RightPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.ListBounds.Y, UiScrollBar.Width, this.ListBounds.Height);

    public UiRowList Rows(ScrollRange range) => new(this.ListBounds, RowHeight, RowPitch, range);

    public void Fit(ScrollRange range, int total) => range.Resize(total, UiRowList.Fitting(this.ListBounds.Height, RowHeight, RowPitch));

    /// <summary>The title button of the row shown at <paramref name="visible"/>.</summary>
    public RectangleF UseTitleRect(int visible)
    {
        RectangleF list = this.ListBounds;
        return new RectangleF(list.Right - UseWidth - UiMetrics.Space2, list.Y + (visible * RowPitch) + ((RowHeight - UseHeight) * 0.5f), UseWidth, UseHeight);
    }

    /// <summary>Width of a row's progress line and gauge: a titled row keeps the room of its title button free.</summary>
    public float ProgressWidth(bool titled) =>
        this.ListBounds.Width - TickWidth - UiMetrics.Space2 - (titled ? UseWidth + UiMetrics.Space2 : 0f);
}
