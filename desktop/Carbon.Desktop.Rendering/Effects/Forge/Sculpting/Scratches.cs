// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>
/// The wear of a damaged item: a few short slanting cuts into its own picture. Made once when the item is read; its
/// array is reused.
/// </summary>
internal sealed class Scratches
{
    /// <summary>Cuts on a damaged item.</summary>
    public const int Count = 6;

    private const int Length = 4;

    private readonly byte[] _cut = new byte[ItemCells.Size * ItemCells.Size];

    /// <summary>Gets which cut a cell lies on, from 0, or <c>-1</c>.</summary>
    public int CutAt(int column, int row) => ItemCells.Inside(column, row) ? _cut[(row * ItemCells.Size) + column] - 1 : -1;

    public void Carve(ItemCells cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        Array.Clear(_cut);
        int width = cells.Right - cells.Left;
        for (int i = 0; i < Count && width > 0; i++)
        {
            // Spread along the item: each cut takes its own part of the width and looks for metal there.
            int column = cells.Left + (width * ((i * 2) + 1) / (Count * 2));
            int row = Seek(cells, column, i);
            for (int k = 0; k < Length && row >= 0; k++)
            {
                if (cells.KindAt(column + k - 1, row - k + 1) == CellKind.Body)
                {
                    _cut[((row - k + 1) * ItemCells.Size) + column + k - 1] = (byte)(i + 1);
                }
            }
        }
    }

    private static int Seek(ItemCells cells, int column, int index)
    {
        int count = 0;
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            count += cells.KindAt(column, row) == CellKind.Body ? 1 : 0;
        }

        int wanted = count > 0 ? (int)(SmithMath.Hash(index + 500) * count) : -1;
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            if (cells.KindAt(column, row) == CellKind.Body && wanted-- == 0)
            {
                return row;
            }
        }

        return -1;
    }
}
