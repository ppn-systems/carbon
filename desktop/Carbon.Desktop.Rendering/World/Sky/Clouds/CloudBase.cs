// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>
/// The underside of one cloud: scalloped with shallow bumps of uneven width and drawn in at both ends, so that it is never
/// a straight slab that sticks out past its lumps. The bumps follow the cloud and not the screen, so a drifting cloud keeps
/// its shape.
/// </summary>
internal readonly struct CloudBase
{
    // A bump is this wide, give or take the jitter: the longest level stretch stays under twenty cells.
    private const int Period = 16;
    private const int Jitter = 4;

    // How much further than the end trim a column outside the base is cut.
    private const int Beyond = 3;

    private readonly int _left;
    private readonly int _right;
    private readonly int _trim;
    private readonly int _notch;
    private readonly int _seed;

    /// <summary>Makes the underside of a cloud whose lumps reach from column <paramref name="left"/> to <paramref name="right"/>.</summary>
    public CloudBase(int left, int right, int size, bool turned)
    {
        _left = left;
        _right = right;
        _trim = Math.Clamp((size / 3) + 1, 2, 4);
        _notch = size < 7 ? 1 : 2;
        _seed = (size * 2) + (turned ? 1 : 0);
    }

    /// <summary>Gets the most rows any column is cut by.</summary>
    public int Deepest => _trim + Beyond;

    /// <summary>Returns how many rows the underside stands above the cloud's base in <paramref name="column"/>.</summary>
    public int Rise(int column)
    {
        int inside = Math.Min(column - _left, _right - column);
        if (inside < _trim)
        {
            return Math.Min(this.Deepest, _trim - inside);
        }

        int bump = (column - _left) / Period;
        int rise = 0;
        for (int k = bump - 1; k <= bump + 1; k++)
        {
            (int at, int depth) = this.Notch(k);
            int away = Math.Abs(column - at);
            rise = Math.Max(rise, away <= 1 ? depth : away <= 3 ? depth - 1 : 0);
        }

        return rise;
    }

    /// <summary>
    /// Paints the cells of one row from <paramref name="left"/> to <paramref name="right"/> that belong to a layer whose
    /// underside is this one, resting on <paramref name="floor"/> and at most <paramref name="thickness"/> cells thick.
    /// </summary>
    public void Span(ICellCanvas canvas, int left, int right, int row, int floor, int thickness, ColorRgba color)
    {
        int above = floor - row;
        if (above >= this.Deepest && above < thickness)
        {
            canvas.Span(left, right, row, color);
            return;
        }

        int from = left;
        for (int column = left; column <= right; column++)
        {
            int height = column < right ? above - this.Rise(column) : -1;
            if (height < 0 || height >= thickness)
            {
                if (column > from)
                {
                    canvas.Span(from, column, row, color);
                }

                from = column + 1;
            }
        }
    }

    // The crease between two bumps: where it lies and how far up it reaches, both of the cloud's own.
    private (int At, int Depth) Notch(int bump)
    {
        int key = (_seed * 31) + bump;
        return (_left + (bump * Period) + CellHash.Range(key, 207, -Jitter, Jitter), CellHash.Range(key, 209, 1, _notch));
    }
}
