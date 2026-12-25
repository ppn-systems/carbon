// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Codex;

/// <summary>Where the world atlas draws and is hit.</summary>
internal readonly record struct CodexAtlasLayout(CodexModalLayout Modal)
{
    public const int Columns = 4;
    public const float TileHeight = 86f;
    public const float RowHeight = 30f;
    public const float RowPitch = 32f;

    private const float GridTop = 28f;
    private const float NativesTop = 94f;

    public RectangleF TileRect(int index)
    {
        RectangleF pane = this.Modal.LeftPane;
        float width = MathF.Floor((pane.Width - (UiMetrics.CardInset * 2f) - (UiMetrics.Space2 * (Columns - 1))) / Columns);
        float height = MathF.Min(TileHeight, MathF.Floor((pane.Height - UiMetrics.CardInset - GridTop - UiMetrics.CardInset - (UiMetrics.Space2 * 3f)) / 4f));
        return new RectangleF(
            pane.X + UiMetrics.CardInset + (index % Columns * (width + UiMetrics.Space2)),
            pane.Y + UiMetrics.CardInset + GridTop + (index / Columns * (height + UiMetrics.Space2)),
            width,
            height);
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

    public UiRowList Rows(ScrollRange range) => new(this.NativesBounds, RowHeight, RowPitch, range);

    public void Fit(ScrollRange range, int total) => range.Resize(total, UiRowList.Fitting(this.NativesBounds.Height, RowHeight, RowPitch));
}
