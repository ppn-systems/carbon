// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Controls;

/// <summary>Where the rows of a list are drawn and which one is under a point: drawing, clicks and focus read it alike.</summary>
/// <param name="Bounds">The list's area.</param>
/// <param name="RowHeight">Height of one row.</param>
/// <param name="Pitch">Distance between the tops of two rows.</param>
/// <param name="Range">Which rows show.</param>
internal readonly record struct UiRowList(RectangleF Bounds, float RowHeight, float Pitch, ScrollRange Range)
{
    /// <summary>Gets how many rows fit in <paramref name="height"/>.</summary>
    public static int Fitting(float height, float rowHeight, float pitch) =>
        height < rowHeight ? 0 : 1 + (int)MathF.Floor((height - rowHeight) / pitch);

    /// <summary>Gets the number of rows drawn now.</summary>
    public int Drawn => Math.Min(this.Range.Visible, this.Range.Total - this.Range.First);

    /// <summary>Gets where row <paramref name="index"/> of the list is, or nothing when it does not show.</summary>
    public bool TryGetRect(int index, out RectangleF rect)
    {
        int at = index - this.Range.First;
        rect = at < 0 || at >= this.Drawn ? default : new RectangleF(this.Bounds.X, this.Bounds.Y + (at * this.Pitch), this.Bounds.Width, this.RowHeight);
        return rect.Height > 0f;
    }

    /// <summary>Finds the drawn row under <paramref name="point"/>.</summary>
    public bool TryHit(Vector2 point, out int index)
    {
        index = -1;
        if (!this.Bounds.Contains(point))
        {
            return false;
        }

        int at = (int)MathF.Floor((point.Y - this.Bounds.Y) / this.Pitch);
        if (at < 0 || at >= this.Drawn || point.Y >= this.Bounds.Y + (at * this.Pitch) + this.RowHeight)
        {
            return false;
        }

        index = this.Range.First + at;
        return true;
    }
}
