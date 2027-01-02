// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Controls.Layout;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Codex.Compendium;

/// <summary>Where the world atlas draws and is hit.</summary>
internal readonly record struct CodexAtlasLayout(CodexModalLayout Modal)
{
    public const int Columns = 4;
    public const float TileHeight = 86f;

    private const float GridTop = 28f;
    private const int Rows = (CodexBiomeNames.Count + Columns - 1) / Columns;
    public const float DescriptionTop = 66f;
    public const float DescriptionLines = 5f;
    public const float PictureHeight = 40f;

    private const float NativesTop = DescriptionTop + (DescriptionLines * CodexProse.LineHeight) + 30f;

    public RectangleF TileRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        float width = MathF.Floor((pane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space1 * (Columns - 1))) / Columns);
        float height = MathF.Min(TileHeight, MathF.Floor((pane.Height - UiMetrics.CardInset - GridTop - UiMetrics.CardInset - (UiMetrics.Space2 * (Rows - 1))) / Rows));
        return new RectangleF(
            pane.X + UiMetrics.CardInset + (index % Columns * (width + UiMetrics.Space1)),
            pane.Y + UiMetrics.CardInset + GridTop + (index / Columns * (height + UiMetrics.Space2)),
            width,
            height);
    }

    /// <summary>Gets the room of the land's description, over those who live there.</summary>
    public RectangleF Description => new(
        this.Modal.RightPane.X + UiMetrics.CardInset,
        this.Modal.RightPane.Y + DescriptionTop,
        this.Modal.RightPane.Width - (UiMetrics.CardInset * 2f),
        DescriptionLines * CodexProse.LineHeight);

    /// <summary>Gets the picture of the land in the tile <paramref name="index"/>; its name stands under it.</summary>
    public RectangleF PictureRect(int index)
    {
        RectangleF tile = this.TileRect(index);
        return new RectangleF(tile.X + 3f, tile.Y + 3f, tile.Width - 6f, MathF.Min(PictureHeight, tile.Height - 6f));
    }

    /// <summary>Gets the room of the land's name in the tile <paramref name="index"/>, under its picture.</summary>
    public RectangleF NameRect(int index)
    {
        RectangleF tile = this.TileRect(index);
        float top = this.PictureRect(index).Bottom + 2f;
        return new RectangleF(tile.X + 1f, top, tile.Width - 2f, tile.Bottom - 2f - top);
    }

    public RectangleF NativesBounds
    {
        get
        {
            RectangleF pane = this.Modal.RightPane;
            return new RectangleF(
                pane.X + UiMetrics.CardInset,
                pane.Y + NativesTop,
                pane.Width - (UiMetrics.CardInset * 2f) - UiScrollBar.Width - UiMetrics.Space1,
                pane.Height - NativesTop - UiMetrics.CardInset);
        }
    }

    public RectangleF Track => new(
        this.Modal.RightPane.Right - UiMetrics.CardInset - UiScrollBar.Width, this.NativesBounds.Y, UiScrollBar.Width, this.NativesBounds.Height);

    public CodexCellGrid Natives(ScrollRange range) => new(this.NativesBounds, range, CreatureCell.Width, CreatureCell.Height);
}
