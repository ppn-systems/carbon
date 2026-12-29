// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The barrier of the rays that make up one wide way. They run side by side, so nearly every step a later ray takes from
/// tile to tile the first has taken before: those it found open are remembered, in order, and not looked into again.
/// </summary>
internal ref struct WideWayBarrier(WayBarrier way, Span<long> steps) : IRayBarrier
{
    // How far past the expected step one is looked for: a ray may cross a tile that the one before it only passed by.
    private const int Reach = 4;

    private readonly WayBarrier _way = way;

    // The tiles the first ray went through, one after another.
    private readonly Span<long> _path = steps;
    private int _length;
    private int _expected;
    private bool _isKnown;

    public static bool PassesCorners => WayBarrier.PassesCorners;

    /// <summary>Begins the next ray: from now on the first one's path is what is expected.</summary>
    public void NextRay()
    {
        _isKnown = true;
        _expected = 0;
    }

    public bool Closes(int fromX, int fromY, int x, int y)
    {
        long from = Pack(fromX, fromY);
        long to = Pack(x, y);
        if (_isKnown && this.WasOpen(from, to))
        {
            return false;
        }

        if (_way.Closes(fromX, fromY, x, y))
        {
            return true;
        }

        if (!_isKnown && _length < _path.Length)
        {
            _path[_length++] = to;
        }

        return false;
    }

    private bool WasOpen(long from, long to)
    {
        int end = Math.Min(_length, _expected + Reach);
        for (int i = _expected; i < end; i++)
        {
            // A ray starts in a tile that it comes to from nowhere. One the first ray came to is open in itself.
            if (_path[i] == to && (from == to || (i > 0 && _path[i - 1] == from)))
            {
                _expected = i + 1;
                return true;
            }
        }

        return false;
    }

    private static long Pack(int x, int y) => TileKey.Pack(x, y);
}
