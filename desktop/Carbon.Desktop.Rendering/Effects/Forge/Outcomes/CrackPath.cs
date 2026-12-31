// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge.Outcomes;

/// <summary>
/// The jagged crack of one item: a row for every column of its picture, zigzagging along its middle. Made once when the
/// item is read; its array is reused.
/// </summary>
internal sealed class CrackPath
{
    private readonly int[] _rows = new int[ItemCells.Size];
    private int _left;
    private int _right;

    public void Trace(ItemCells cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _left = cells.Left;
        _right = cells.Right;
        int from = _left;
        int fromRow = Middle(cells, _left, (cells.Top + cells.Bottom) / 2);
        for (int tooth = 1; from < _right; tooth++)
        {
            // Teeth of uneven length, thrown to one side and then the other of the item's middle.
            int to = Math.Min(from + 3 + (int)(3f * SmithMath.Hash(tooth + 700)), _right);
            int swing = 1 + (int)(0.9f * SmithMath.Hash(tooth + 720));
            int toRow = Middle(cells, Math.Min(to, _right - 1), fromRow) + (tooth % 2 == 0 ? swing : -swing);
            for (int column = from; column < to; column++)
            {
                _rows[column] = (int)MathF.Round(float.Lerp(fromRow, toRow, (float)(column - from) / (to - from)));
            }

            from = to;
            fromRow = toRow;
        }
    }

    private static int Middle(ItemCells cells, int column, int otherwise)
    {
        int sum = 0;
        int count = 0;
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            if (cells.KindAt(column, row) is CellKind.Body or CellKind.Outline)
            {
                sum += row;
                count++;
            }
        }

        return count > 0 ? sum / count : otherwise;
    }

    /// <summary>
    /// Gets how many rows the cell is below the open part of the crack (negative above it, 0 in it, a great number where
    /// no crack is). The crack opens in three steps and closes from both ends.
    /// </summary>
    /// <param name="column">Column of the picture.</param>
    /// <param name="row">Row of the picture.</param>
    /// <param name="steps">Thirds opened, <c>0..3</c>.</param>
    /// <param name="closed">Share closed again, <c>0..1</c>.</param>
    public int Distance(int column, int row, int steps, float closed)
    {
        int width = _right - _left;
        if (width <= 0 || steps <= 0 || column < _left || column >= _right)
        {
            return int.MaxValue;
        }

        int shut = (int)MathF.Round(closed * width * 0.5f);
        int from = _left + 1 + shut;
        int to = Math.Min(_left + (width * Math.Min(steps, 3) / 3), _right - 1 - shut);
        if (column < from || column >= to)
        {
            return int.MaxValue;
        }

        // A step between two columns is part of the crack too.
        int here = _rows[column];
        int before = column > _left ? _rows[column - 1] : here;
        int low = Math.Max(here, before);
        int high = Math.Min(here, before);
        return row > low ? row - low : row < high ? row - high : 0;
    }
}
