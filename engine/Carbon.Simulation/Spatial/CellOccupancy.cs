// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Carbon.Simulation.Spatial;

/// <summary>
/// Which cells of a row are occupied, one bit per cell in words of 64 cells, so that a region query visits only the cells
/// that hold something. A word is dropped once it is empty.
/// </summary>
internal sealed class CellOccupancy
{
    private readonly Dictionary<ulong, ulong> _words = new(512);

    /// <summary>Records that <paramref name="cell"/> holds something.</summary>
    public void Occupy(CellCoord cell) =>
        CollectionsMarshal.GetValueRefOrAddDefault(_words, WordKey(cell.X >> 6, cell.Y), out _) |= 1UL << (cell.X & 63);

    /// <summary>Records that <paramref name="cell"/>, which was occupied, is empty now.</summary>
    public void Vacate(CellCoord cell)
    {
        ulong key = WordKey(cell.X >> 6, cell.Y);
        ulong remaining = _words[key] & ~(1UL << (cell.X & 63));
        if (remaining == 0UL)
        {
            _ = _words.Remove(key);
        }
        else
        {
            _words[key] = remaining;
        }
    }

    /// <summary>Gets the occupied cells <c>word * 64</c> to <c>word * 64 + 63</c> of row <paramref name="y"/>, if any.</summary>
    public bool TryGetWord(int word, int y, out ulong occupied) => _words.TryGetValue(WordKey(word, y), out occupied);

    private static ulong WordKey(int word, int y) => SpatialHashGrid2D.HashKey(new CellCoord(word, y));
}
