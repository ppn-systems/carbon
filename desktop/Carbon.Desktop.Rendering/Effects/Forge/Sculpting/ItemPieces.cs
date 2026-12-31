// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>
/// The pieces an item breaks into, cut from its own picture: every cell of the picture belongs to exactly one of them,
/// the one whose seed is nearest. The seeds are spread as far apart as the shape lets them. Made once when the item is
/// read; its arrays are reused.
/// </summary>
internal sealed class ItemPieces
{
    /// <summary>Pieces an item breaks into.</summary>
    public const int Wanted = 8;

    private readonly byte[] _owner = new byte[ItemCells.Size * ItemCells.Size];
    private readonly Piece[] _pieces = new Piece[Wanted];
    private readonly (int Column, int Row)[] _seeds = new (int, int)[Wanted];

    public int Count { get; private set; }

    public Piece this[int index] => _pieces[index];

    /// <summary>Gets the piece a cell belongs to, or <c>-1</c>.</summary>
    public int OwnerAt(int column, int row) => ItemCells.Inside(column, row) ? _owner[(row * ItemCells.Size) + column] - 1 : -1;

    public void Cut(ItemCells cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        Array.Clear(_owner);
        this.Count = 0;
        this.Scatter(cells);
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            for (int column = cells.Left; column < cells.Right; column++)
            {
                if (Solid(cells, column, row))
                {
                    _owner[(row * ItemCells.Size) + column] = (byte)(this.Nearest(column, row, out _) + 1);
                }
            }
        }

        for (int i = 0; i < this.Count; i++)
        {
            _pieces[i] = this.Measure(cells, i);
        }
    }

    private static bool Solid(ItemCells cells, int column, int row) => cells.KindAt(column, row) is CellKind.Outline or CellKind.Body;

    // Farthest point first: each new seed is the cell farthest from all seeds so far.
    private void Scatter(ItemCells cells)
    {
        while (this.Count < Wanted)
        {
            int farthest = -1;
            (int Column, int Row) pick = default;
            for (int row = cells.Top; row < cells.Bottom; row++)
            {
                for (int column = cells.Left; column < cells.Right; column++)
                {
                    if (!Solid(cells, column, row))
                    {
                        continue;
                    }

                    int distance = int.MaxValue;
                    if (this.Count > 0)
                    {
                        _ = this.Nearest(column, row, out distance);
                    }

                    if (distance > farthest)
                    {
                        farthest = distance;
                        pick = (column, row);
                    }
                }
            }

            if (farthest <= 0)
            {
                return;
            }

            _seeds[this.Count++] = pick;
        }
    }

    private int Nearest(int column, int row, out int distance)
    {
        int nearest = 0;
        distance = int.MaxValue;
        for (int i = 0; i < this.Count; i++)
        {
            int dx = column - _seeds[i].Column;
            int dy = row - _seeds[i].Row;
            int d = (dx * dx) + (dy * dy);
            if (d < distance)
            {
                distance = d;
                nearest = i;
            }
        }

        return nearest;
    }

    private Piece Measure(ItemCells cells, int index)
    {
        int left = ItemCells.Size;
        int right = 0;
        int top = ItemCells.Size;
        int bottom = 0;
        for (int row = cells.Top; row < cells.Bottom; row++)
        {
            for (int column = cells.Left; column < cells.Right; column++)
            {
                if (this.OwnerAt(column, row) == index)
                {
                    left = Math.Min(left, column);
                    right = Math.Max(right, column + 1);
                    top = Math.Min(top, row);
                    bottom = Math.Max(bottom, row + 1);
                }
            }
        }

        return new Piece(left, top, right, bottom);
    }

    /// <summary>The box of one piece in the picture.</summary>
    public readonly record struct Piece(int Left, int Top, int Right, int Bottom);
}
