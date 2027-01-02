// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Codex.Effects;

/// <summary>Where the effects page draws and is hit.</summary>
internal readonly record struct CodexEffectsLayout(CodexModalLayout Modal)
{
    public const int Filters = 3;
    public const int Columns = 3;
    public const float CellHeight = 74f;
    public const float IconSize = 40f;
    public const float PageIconSize = 72f;

    public RectangleF WallBounds
    {
        get
        {
            RectangleF pane = this.Modal.LeftPane;
            float top = this.FilterRect(0).Bottom + UiMetrics.WindowCardGap;
            float width = pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1;
            return new RectangleF(pane.X + UiMetrics.CardInset, top, width, pane.Bottom - UiMetrics.CardInset - top);
        }
    }

    public RectangleF Track => new(
        this.Modal.LeftPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.WallBounds.Y, UiScrollBar.Width, this.WallBounds.Height);

    public CodexCellGrid Wall(ScrollRange range) => new(
        this.WallBounds, range, MathF.Floor((this.WallBounds.Width - ((Columns - 1) * ItemCell.Gap)) / Columns), CellHeight);

    public RectangleF FilterRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        float width = MathF.Floor((pane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space1 * (Filters - 1))) / Filters);
        return new RectangleF(pane.X + UiMetrics.CardInset + (index * (width + UiMetrics.Space1)), pane.Y + UiMetrics.CardInset, width, UiChip.Height);
    }

    public static RectangleF IconIn(in RectangleF cell) =>
        new(cell.X + MathF.Floor((cell.Width - IconSize) * 0.5f), cell.Y + 3f, IconSize, IconSize);

    public static RectangleF NameIn(in RectangleF cell) =>
        new(cell.X + 2f, cell.Y + IconSize + 5f, cell.Width - 4f, cell.Height - IconSize - 6f);

    public RectangleF PageIcon => new(
        this.Modal.RightPane.X + UiMetrics.CardInset, this.Modal.RightPane.Y + UiMetrics.CardInset, PageIconSize, PageIconSize);

    /// <summary>Gets the column beside the icon: the name and whether it is good or bad.</summary>
    public RectangleF Title
    {
        get
        {
            RectangleF icon = this.PageIcon;
            float x = icon.Right + UiMetrics.CardInset;
            return new RectangleF(x, icon.Y, this.Modal.RightPane.Right - UiMetrics.CardInset - x, icon.Height);
        }
    }

    public RectangleF Text
    {
        get
        {
            RectangleF pane = this.Modal.RightPane;
            float top = this.PageIcon.Bottom + UiMetrics.CardInset;
            return new RectangleF(
                pane.X + UiMetrics.CardInset,
                top,
                pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                Math.Max(CodexProse.LineHeight, pane.Bottom - UiMetrics.CardInset - top));
        }
    }

    public RectangleF TextTrack => new(
        this.Modal.RightPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.Text.Y, UiScrollBar.Width, this.Text.Height);
}
