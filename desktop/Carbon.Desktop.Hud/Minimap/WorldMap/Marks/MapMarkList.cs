// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>The marks of one frame, in fixed buffers, ordered from the lowest rank to the highest.</summary>
internal sealed class MapMarkList
{
    public const int Capacity = 512;

    private const int Ranks = (int)MapMarkRank.Hero + 1;

    private readonly MapMark[] _added = new MapMark[Capacity];
    private readonly MapMark[] _ordered = new MapMark[Capacity];
    private readonly int[] _starts = new int[Ranks];
    private int _count;

    /// <summary>Gets the marks, lowest rank first; call <see cref="Order"/> after the last <see cref="Add"/>.</summary>
    public ReadOnlySpan<MapMark> Marks => _ordered.AsSpan(0, _count);

    public void Clear() => _count = 0;

    /// <summary>Adds a mark; a full list drops it, so the important ones are added first.</summary>
    public void Add(in MapMark mark)
    {
        if (_count < Capacity)
        {
            _added[_count++] = mark;
        }
    }

    /// <summary>Sorts by rank, keeping the order of equals.</summary>
    public void Order()
    {
        Array.Clear(_starts);
        for (int i = 0; i < _count; i++)
        {
            _starts[(int)_added[i].Rank]++;
        }

        int start = 0;
        for (int rank = 0; rank < Ranks; rank++)
        {
            int count = _starts[rank];
            _starts[rank] = start;
            start += count;
        }

        for (int i = 0; i < _count; i++)
        {
            _ordered[_starts[(int)_added[i].Rank]++] = _added[i];
        }
    }
}
