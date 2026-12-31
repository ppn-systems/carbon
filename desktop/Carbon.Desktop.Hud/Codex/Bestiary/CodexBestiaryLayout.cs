// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex.Bestiary;

/// <summary>Where the bestiary page draws and is hit.</summary>
internal readonly record struct CodexBestiaryLayout(CodexModalLayout Modal)
{
    public const int Filters = 4;
    public const int WallColumns = 4;
    public const int PlaceColumns = 3;
    public const float StageWidth = 192f;
    public const float StageHeight = 160f;
    public const float LowStageHeight = 128f;
    public const float CaptionHeight = 22f;

    private const float WallWidth = (WallColumns * CreatureCell.Width) + ((WallColumns - 1) * ItemCell.Gap);

    public RectangleF WallBounds
    {
        get
        {
            RectangleF pane = this.Modal.LeftPane;
            float top = this.FilterRect(0).Bottom + UiMetrics.WindowCardGap;
            return new RectangleF(pane.X + UiMetrics.CardInset, top, WallWidth, pane.Bottom - UiMetrics.CardInset - top);
        }
    }

    public RectangleF Track => new(
        this.Modal.LeftPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.WallBounds.Y, UiScrollBar.Width, this.WallBounds.Height);

    public CodexCellGrid Wall(ScrollRange range) => new(this.WallBounds, range, CreatureCell.Width, CreatureCell.Height);

    public RectangleF FilterRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        float width = MathF.Floor((pane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space1 * (Filters - 1))) / Filters);
        return new RectangleF(pane.X + UiMetrics.CardInset + (index * (width + UiMetrics.Space1)), pane.Y + UiMetrics.CardInset, width, UiChip.Height);
    }

    /// <summary>
    /// Gets the stage of the creature: lower when the full one would leave the drops under <paramref name="places"/> places
    /// without a row.
    /// </summary>
    public RectangleF Stage(int places)
    {
        float height = this.DropsBottom(places, StageHeight) + CaptionHeight + ItemCell.Medium
            <= this.Modal.RightPane.Bottom - UiMetrics.CardInset ? StageHeight : LowStageHeight;
        return new RectangleF(this.Modal.RightPane.X + UiMetrics.CardInset, this.Modal.RightPane.Y + UiMetrics.CardInset, StageWidth, height);
    }

    /// <summary>Gets the column beside the stage: name, level, numbers and the way of knowledge.</summary>
    public RectangleF Facts
    {
        get
        {
            float x = this.Modal.RightPane.X + UiMetrics.CardInset + StageWidth + UiMetrics.CardInset;
            return new RectangleF(
                x, this.Modal.RightPane.Y + UiMetrics.CardInset, this.Modal.RightPane.Right - UiMetrics.CardInset - x, LowStageHeight);
        }
    }

    public float PlacesCaptionY(int places) => this.Stage(places).Bottom + UiMetrics.CardInset;

    /// <summary>Gets the place <paramref name="index"/> of <paramref name="places"/>: every one of them shows, three to a row.</summary>
    public RectangleF PlaceRect(int index, int places)
    {
        float width = MathF.Floor((this.Modal.RightPane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space1 * (PlaceColumns - 1))) / PlaceColumns);
        return new RectangleF(
            this.Modal.RightPane.X + UiMetrics.CardInset + (index % PlaceColumns * (width + UiMetrics.Space1)),
            this.PlacesCaptionY(places) + CaptionHeight + (index / PlaceColumns * ItemRow.CompactPitch),
            width,
            ItemRow.CompactHeight);
    }

    /// <summary>Gets where the drops begin, under the rows of <paramref name="places"/> places (one row at least).</summary>
    public float DropsCaptionY(int places) => this.DropsBottom(places, this.Stage(places).Height);

    /// <summary>Gets the cells of the drops, scrolled by <paramref name="range"/>.</summary>
    public CodexCellGrid Drops(int places, ScrollRange range)
    {
        float top = this.DropsCaptionY(places) + CaptionHeight;
        return new CodexCellGrid(
            new RectangleF(
                this.Modal.RightPane.X + UiMetrics.CardInset,
                top,
                this.Modal.RightPane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                Math.Max(0f, this.Modal.RightPane.Bottom - UiMetrics.CardInset - top)),
            range);
    }

    private float DropsBottom(int places, float stage) =>
        this.Modal.RightPane.Y + UiMetrics.CardInset + stage + UiMetrics.CardInset + CaptionHeight
        + ((Math.Max(1, places) - 1) / PlaceColumns * ItemRow.CompactPitch) + ItemRow.CompactHeight + UiMetrics.CardInset;
}
