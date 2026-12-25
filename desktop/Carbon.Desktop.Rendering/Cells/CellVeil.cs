// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>
/// A picture painted opaque in memory and then laid at one opacity, every cell filled once: what overlaps in it does not
/// show through itself while it fades.
/// </summary>
internal sealed class CellVeil : ICellCanvas
{
    private ColorRgba[] _cells = [];
    private int _columns;
    private int _rows;

    /// <summary>Empties the picture and sizes it.</summary>
    public void Clear(int columns, int rows)
    {
        (_columns, _rows) = (columns, rows);
        if (_cells.Length < columns * rows)
        {
            _cells = new ColorRgba[columns * rows];
        }

        Array.Clear(_cells);
    }

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        int left = Math.Max(0, x);
        int right = Math.Min(_columns, x + width);
        for (int row = Math.Max(0, y); row < Math.Min(_rows, y + height) && right > left; row++)
        {
            _cells.AsSpan((row * _columns) + left, right - left).Fill(color);
        }
    }

    /// <summary>Paints the picture on <paramref name="canvas"/> at <paramref name="opacity"/>, a run of one colour at a time.</summary>
    public void Lay(ICellCanvas canvas, float opacity)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        byte alpha = (byte)(255f * Math.Clamp(opacity, 0f, 1f));
        if (alpha == 0)
        {
            return;
        }

        for (int row = 0; row < _rows; row++)
        {
            int start = 0;
            for (int column = 1; column <= _columns; column++)
            {
                ColorRgba color = _cells[(row * _columns) + start];
                if (column < _columns && _cells[(row * _columns) + column].PackedValue == color.PackedValue)
                {
                    continue;
                }

                if (color.A > 0)
                {
                    canvas.Fill(start, row, column - start, 1, color.WithAlpha(alpha));
                }

                start = column;
            }
        }
    }
}
