// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.AI.Systems;

/// <summary>
/// The positions an actor must be far from, all of them, to think less often (ADR-112 D1). Kept sorted by X so a query
/// reads only those within one radius along that axis. Allocates only when the number of watchers passes its capacity.
/// </summary>
internal sealed class AiWatchers
{
    private float[] _x = new float[16];
    private float[] _y = new float[16];
    private int _count;
    private bool _sorted = true;

    public void Clear()
    {
        _count = 0;
        _sorted = true;
    }

    public void Add(Vector2 position)
    {
        if (_count == _x.Length)
        {
            Array.Resize(ref _x, _count * 2);
            Array.Resize(ref _y, _count * 2);
        }

        _x[_count] = position.X;
        _y[_count] = position.Y;
        _count++;
        _sorted = false;
    }

    /// <summary>Gets whether any watcher stands within <paramref name="radius"/> of <paramref name="position"/>.</summary>
    public bool AnyWithin(Vector2 position, float radius)
    {
        if (!_sorted)
        {
            _x.AsSpan(0, _count).Sort(_y.AsSpan(0, _count));
            _sorted = true;
        }

        int first = _x.AsSpan(0, _count).BinarySearch(position.X - radius);
        if (first < 0)
        {
            first = ~first;
        }

        // Equal X values may sit on either side of the found one.
        while (first > 0 && _x[first - 1] >= position.X - radius)
        {
            first--;
        }

        float radiusSquared = radius * radius;
        for (int i = first; i < _count && _x[i] <= position.X + radius; i++)
        {
            float dx = _x[i] - position.X;
            float dy = _y[i] - position.Y;
            if ((dx * dx) + (dy * dy) <= radiusSquared)
            {
                return true;
            }
        }

        return false;
    }
}
