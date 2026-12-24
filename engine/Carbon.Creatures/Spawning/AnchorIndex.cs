// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// The players of one scan by ground cell, so that asking who is near a point costs one lookup. Every player is listed in
/// the nine cells around theirs, each one reach wide: the list of a point's cell holds everyone within the reach of it.
/// Every monster looks its cell up on every scan, so a list is one block of memory and the cells are an open-addressing
/// table of their own. Rebuilt each scan, and allocates only when there are more players than ever before.
/// </summary>
internal sealed class AnchorIndex
{
    private const int ListedPerAnchor = 9;

    private Cell[] _cells = new Cell[1024];
    private Entry[] _entries = new Entry[256];
    private int _shift = 64 - 10;
    private float _inverseCellSize = 1f;

    /// <summary>Lists <paramref name="anchors"/> so that everyone within <paramref name="reach"/> of a point is found.</summary>
    public void Build(ReadOnlySpan<ScanAnchor> anchors, float reach)
    {
        _inverseCellSize = 1f / reach;
        int listed = anchors.Length * ListedPerAnchor;
        if (_entries.Length < listed)
        {
            _entries = new Entry[listed * 2];
        }

        // At most half full, so a probe ends after a step or two.
        int size = (int)BitOperations.RoundUpToPowerOf2((uint)(listed * 2));
        if (size > _cells.Length)
        {
            _cells = new Cell[size];
            _shift = 64 - BitOperations.Log2((uint)size);
        }

        Array.Clear(_cells);

        // Count each cell's players, give every cell its block, then fill the blocks in the order of the players.
        foreach (ref readonly ScanAnchor anchor in anchors)
        {
            int cx = this.ToCell(anchor.Position.X);
            int cy = this.ToCell(anchor.Position.Y);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    ulong key = Key(cx + dx, cy + dy);
                    ref Cell cell = ref _cells[this.Slot(key)];
                    cell.Key = key;
                    cell.Listed++;
                }
            }
        }

        int start = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            _cells[i].Start = start;
            start += _cells[i].Listed;
        }

        for (int a = 0; a < anchors.Length; a++)
        {
            int cx = this.ToCell(anchors[a].Position.X);
            int cy = this.ToCell(anchors[a].Position.Y);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    ref Cell cell = ref _cells[this.Slot(Key(cx + dx, cy + dy))];
                    _entries[cell.Start + cell.Filled++] = new Entry(anchors[a].Position, a);
                }
            }
        }
    }

    /// <summary>Gets everyone within the reach of <paramref name="position"/>, and some further away.</summary>
    public ReadOnlySpan<Entry> Around(Vector2 position)
    {
        ref readonly Cell cell = ref _cells[this.Slot(Key(this.ToCell(position.X), this.ToCell(position.Y)))];
        return _entries.AsSpan(cell.Start, cell.Listed);
    }

    // The high bits of the product are the well-mixed ones. Multiplying by an odd number keeps different cells apart.
    private static ulong Key(int x, int y) => unchecked((((ulong)(uint)x << 32) | (uint)y) * 0x9E3779B97F4A7C15UL);

    // The cell's place in the table, or the empty place where it would go.
    private int Slot(ulong key)
    {
        int mask = _cells.Length - 1;
        int slot = (int)(key >> _shift);
        while (_cells[slot].Listed != 0 && _cells[slot].Key != key)
        {
            slot = (slot + 1) & mask;
        }

        return slot;
    }

    private int ToCell(float value) => (int)MathF.Floor(value * _inverseCellSize);

    /// <summary>A player in a cell's list: where they stand and which anchor of the scan they are.</summary>
    public readonly record struct Entry(Vector2 Position, int Anchor);

    private struct Cell
    {
        public ulong Key;
        public int Start;
        public int Listed;
        public int Filled;
    }
}
