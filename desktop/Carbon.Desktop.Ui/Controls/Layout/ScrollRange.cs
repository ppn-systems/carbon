// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Controls.Layout;

/// <summary>Which rows of a list show: the total, how many fit and the first one. A step of +1 shows later rows.</summary>
internal sealed class ScrollRange
{
    /// <summary>Gets the number of rows the list has.</summary>
    public int Total { get; private set; }

    /// <summary>Gets the number of rows that fit.</summary>
    public int Visible { get; private set; }

    /// <summary>Gets the index of the first row shown.</summary>
    public int First { get; private set; }

    /// <summary>Gets the largest first row.</summary>
    public int Max => Math.Max(0, this.Total - this.Visible);

    /// <summary>Gets whether some rows are hidden.</summary>
    public bool IsScrollable => this.Max > 0;

    /// <summary>Sets the size of the list, keeping the first row where it still can be.</summary>
    public void Resize(int total, int visible)
    {
        this.Total = Math.Max(0, total);
        this.Visible = Math.Max(0, visible);
        this.First = Math.Clamp(this.First, 0, this.Max);
    }

    /// <summary>Shows the rows from <paramref name="first"/>; returns whether the view moved.</summary>
    public bool MoveTo(int first)
    {
        int next = Math.Clamp(first, 0, this.Max);
        bool moved = next != this.First;
        this.First = next;
        return moved;
    }

    /// <summary>Moves by <paramref name="rows"/>; returns whether the view moved.</summary>
    public bool Step(int rows) => this.MoveTo(this.First + rows);

    /// <summary>Scrolls as little as it takes to show <paramref name="row"/>.</summary>
    public bool Reveal(int row) =>
        row < this.First ? this.MoveTo(row)
        : row >= this.First + this.Visible && this.MoveTo(row - this.Visible + 1);
}
