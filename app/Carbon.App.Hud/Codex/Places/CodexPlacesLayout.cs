// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Codex.Places;

/// <summary>Where the places page draws and is hit.</summary>
internal readonly record struct CodexPlacesLayout(CodexModalLayout Modal)
{
    public const int Columns = 5;
    public const float CellWidth = 62f;
    public const float CellHeight = 63f;
    public const float PictureWidth = 208f;
    public const float PictureHeight = 136f;

    private const float WallWidth = (Columns * CellWidth) + ((Columns - 1) * ItemCells.ItemCell.Gap);

    public RectangleF WallBounds
    {
        get
        {
            RectangleF pane = this.Modal.LeftPane;
            return new RectangleF(pane.X + UiMetrics.CardInset, pane.Y + UiMetrics.CardInset, WallWidth, pane.Height - (UiMetrics.CardInset * 2f));
        }
    }

    public RectangleF Track => new(
        this.Modal.LeftPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.WallBounds.Y, UiScrollBar.Width, this.WallBounds.Height);

    public RectangleF Picture => new(
        this.Modal.RightPane.X + UiMetrics.CardInset, this.Modal.RightPane.Y + UiMetrics.CardInset, PictureWidth, PictureHeight);

    /// <summary>Gets the column beside the picture: the name and how many were found.</summary>
    public RectangleF Title
    {
        get
        {
            RectangleF picture = this.Picture;
            float x = picture.Right + UiMetrics.CardInset;
            return new RectangleF(x, picture.Y, this.Modal.RightPane.Right - UiMetrics.CardInset - x, picture.Height);
        }
    }

    /// <summary>Gets the room of the text under the picture, beside its scroll bar.</summary>
    public RectangleF Text
    {
        get
        {
            RectangleF pane = this.Modal.RightPane;
            float top = this.Picture.Bottom + UiMetrics.CardInset;
            return new RectangleF(
                pane.X + UiMetrics.CardInset,
                top,
                pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                Math.Max(CodexProse.LineHeight, pane.Bottom - UiMetrics.CardInset - top));
        }
    }

    public RectangleF TextTrack => new(
        this.Modal.RightPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.Text.Y, UiScrollBar.Width, this.Text.Height);

    public CodexCellGrid Wall(ScrollRange range) => new(this.WallBounds, range, CellWidth, CellHeight);
}
