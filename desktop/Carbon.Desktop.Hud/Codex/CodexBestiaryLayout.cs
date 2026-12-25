// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Where the bestiary page draws and is hit.</summary>
internal readonly record struct CodexBestiaryLayout(CodexModalLayout Modal)
{
    public const int Filters = 4;
    public const int HabitatRows = 4;
    public const int DropCells = 8;
    public const float RowHeight = 30f;
    public const float RowPitch = 32f;
    public const float PortraitSide = 128f;
    public const float CaptionHeight = 22f;

    public RectangleF ListBounds
    {
        get
        {
            RectangleF pane = this.Modal.LeftPane;
            float top = this.FilterRect(0).Bottom + UiMetrics.WindowCardGap;
            return new RectangleF(
                pane.X + UiMetrics.CardInset, top, pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                pane.Bottom - UiMetrics.CardInset - top);
        }
    }

    public RectangleF Track => new(
        this.Modal.LeftPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.ListBounds.Y, UiScrollBar.Width, this.ListBounds.Height);

    public RectangleF Portrait => new(this.Modal.RightPane.X + UiMetrics.CardInset, this.Modal.RightPane.Y + UiMetrics.CardInset, PortraitSide, PortraitSide);

    public RectangleF Facts
    {
        get
        {
            float x = this.Portrait.Right + UiMetrics.CardInset;
            return new RectangleF(x, this.Portrait.Y, this.Modal.RightPane.Right - UiMetrics.CardInset - x, PortraitSide);
        }
    }

    public float HabitatCaptionY => this.Portrait.Bottom + UiMetrics.CardInset;

    public float DropsCaptionY => this.HabitatRect(HabitatRows - 1).Bottom + UiMetrics.CardInset;

    public RectangleF FilterRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        float width = MathF.Floor((pane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space1 * (Filters - 1))) / Filters);
        return new RectangleF(pane.X + UiMetrics.CardInset + (index * (width + UiMetrics.Space1)), pane.Y + UiMetrics.CardInset, width, UiChip.Height);
    }

    public UiRowList Rows(ScrollRange range) => new(this.ListBounds, RowHeight, RowPitch, range);

    public void Fit(ScrollRange range, int total) => range.Resize(total, UiRowList.Fitting(this.ListBounds.Height, RowHeight, RowPitch));

    public RectangleF HabitatRect(int index) => new(
        this.Portrait.X,
        this.HabitatCaptionY + CaptionHeight + (index * ItemRow.CompactPitch),
        this.Modal.RightPane.Width - (UiMetrics.CardInset * 2f),
        ItemRow.CompactHeight);

    public RectangleF DropRect(int index) => new(
        this.Portrait.X + (index * (ItemCell.Medium + ItemCell.Gap)), this.DropsCaptionY + CaptionHeight, ItemCell.Medium, ItemCell.Medium);
}
