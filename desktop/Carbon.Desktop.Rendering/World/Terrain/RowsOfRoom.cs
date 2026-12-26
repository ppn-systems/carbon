// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>Walks the distinct rows of a room's front spans, which lie row by row. Walking does not allocate.</summary>
internal ref struct RowsOfRoom(ReadOnlySpan<HouseFrontLayout.Span> spans)
{
    private readonly ReadOnlySpan<HouseFrontLayout.Span> _spans = spans;
    private int _next;

    public int Current { get; private set; }

    public readonly RowsOfRoom GetEnumerator() => this;

    public bool MoveNext()
    {
        while (_next < _spans.Length)
        {
            int row = _spans[_next++].Row;
            if (_next == 1 || row != this.Current)
            {
                this.Current = row;
                return true;
            }
        }

        return false;
    }
}
