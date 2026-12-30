// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using Carbon.Maps.Data;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// A bounded, first-in first-out cache of per-cell world features that computes each cell once, however many threads ask
/// (ADR-114 D2): whoever needs a cell being computed waits for that computation. Only finished cells are trimmed.
/// </summary>
internal sealed class SiteCache<TValue>(int capacity)
    where TValue : struct
{
    private readonly ConcurrentDictionary<long, Lazy<TValue>> _cells = new();
    private readonly ConcurrentQueue<long> _order = new();

    public bool Contains(int x, int y) => _cells.ContainsKey(TileKey.Pack(x, y));

    /// <summary>Gets a cached or in-flight cell without starting one.</summary>
    public bool TryGet(int x, int y, out TValue value)
    {
        if (_cells.TryGetValue(TileKey.Pack(x, y), out Lazy<TValue>? cell))
        {
            value = cell.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Gets a cell only once it is computed: one still in flight is not waited for.</summary>
    public bool TryGetFinished(int x, int y, out TValue value)
    {
        if (_cells.TryGetValue(TileKey.Pack(x, y), out Lazy<TValue>? cell) && cell.IsValueCreated)
        {
            value = cell.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Adds the cell computed by <paramref name="compute"/>, or joins the one already there.</summary>
    public TValue GetOrCompute(int x, int y, Func<TValue> compute)
    {
        Lazy<TValue> active = this.Register(x, y, compute);
        try
        {
            return active.Value;
        }
        catch
        {
            // A Lazy keeps its exception: drop the cell so a later request computes it again.
            _ = _cells.TryRemove(new(TileKey.Pack(x, y), active));
            throw;
        }
    }

    /// <summary>Adds a cell that <paramref name="compute"/> computes once it is asked for, or finds the one already there.</summary>
    public Lazy<TValue> Register(int x, int y, Func<TValue> compute)
    {
        long key = TileKey.Pack(x, y);
        this.Trim();
        Lazy<TValue> created = new(compute, LazyThreadSafetyMode.ExecutionAndPublication);
        Lazy<TValue> active = _cells.GetOrAdd(key, created);
        if (ReferenceEquals(active, created))
        {
            _order.Enqueue(key);
        }

        return active;
    }

    private void Trim()
    {
        int guard = 0;
        while (_cells.Count >= capacity && guard < 8 && _order.TryDequeue(out long oldest))
        {
            guard++;
            if (_cells.TryGetValue(oldest, out Lazy<TValue>? cell) && !cell.IsValueCreated)
            {
                _order.Enqueue(oldest);
                continue;
            }

            _ = _cells.TryRemove(oldest, out _);
        }
    }
}
