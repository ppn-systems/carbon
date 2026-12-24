// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Carbon.Creatures.Systems;

/// <summary>
/// The players of one scan by ground cell, so that asking who is near a point costs one lookup. Every player is listed in
/// the nine cells around theirs: the list of a point's cell holds everyone within one cell size of it. Rebuilt each scan,
/// and allocates only when there are more players than ever before.
/// </summary>
internal sealed class AnchorIndex
{
    private readonly Dictionary<long, int> _heads = new(64);
    private int[] _next = new int[64];
    private int[] _anchors = new int[64];
    private float _cellSize = 1f;
    private int _count;

    /// <summary>Lists <paramref name="anchors"/> in cells of <paramref name="cellSize"/> world units.</summary>
    public void Build(ReadOnlySpan<ScanAnchor> anchors, float cellSize)
    {
        _heads.Clear();
        _cellSize = cellSize;
        _count = 0;
        if (_next.Length < anchors.Length * 9)
        {
            _next = new int[anchors.Length * 18];
            _anchors = new int[anchors.Length * 18];
        }

        for (int a = anchors.Length - 1; a >= 0; a--)
        {
            int cx = this.ToCell(anchors[a].Position.X);
            int cy = this.ToCell(anchors[a].Position.Y);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    ref int head = ref CollectionsMarshal.GetValueRefOrAddDefault(_heads, Key(cx + dx, cy + dy), out bool known);
                    _anchors[_count] = a;
                    _next[_count] = known ? head : -1;
                    head = _count++;
                }
            }
        }
    }

    /// <summary>Gets the first entry of the list around <paramref name="position"/>, or <c>-1</c>.</summary>
    public int First(Vector2 position) =>
        _heads.TryGetValue(Key(this.ToCell(position.X), this.ToCell(position.Y)), out int head) ? head : -1;

    /// <summary>Gets the entry after <paramref name="entry"/>, or <c>-1</c>.</summary>
    public int Next(int entry) => _next[entry];

    /// <summary>Gets the anchor of <paramref name="entry"/>.</summary>
    public int AnchorAt(int entry) => _anchors[entry];

    private static long Key(int x, int y) => ((long)x << 32) | (uint)y;

    private int ToCell(float value) => (int)MathF.Floor(value / _cellSize);
}
