// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Navigation;

/// <summary>
/// The open nodes of a search as a binary heap: the least total cost comes out first, and of equal totals the least cost
/// left. It holds node indices and their costs, and knows where each node sits so a cheaper way can move it forward.
/// </summary>
internal sealed class PathOpenHeap
{
    private readonly record struct Entry(int Node, float F, float H);

    private readonly Entry[] _entries;

    // Where each node sits in the heap, or -1 when it is not in it.
    private readonly int[] _positions;
    private int _count;

    public PathOpenHeap(int capacity)
    {
        _entries = new Entry[capacity];
        _positions = new int[capacity];
        Array.Fill(_positions, -1);
    }

    public void Clear()
    {
        for (int i = 0; i < _count; i++)
        {
            _positions[_entries[i].Node] = -1;
        }

        _count = 0;
    }

    /// <summary>Adds the node, or moves it forward when it is already open and its cost has fallen.</summary>
    public void PushOrRaise(int node, float f, float h)
    {
        int position = _positions[node];
        if (position < 0)
        {
            position = _count++;
        }

        this.SiftUp(position, new Entry(node, f, h));
    }

    public bool TryPop(out int node)
    {
        if (_count == 0)
        {
            node = -1;
            return false;
        }

        node = _entries[0].Node;
        _positions[node] = -1;

        _count--;
        if (_count > 0)
        {
            this.SiftDown(_entries[_count]);
        }

        return true;
    }

    private static bool IsHigherPriority(in Entry a, in Entry b) => a.F < b.F || (a.F == b.F && a.H < b.H);

    private void SiftUp(int index, Entry entry)
    {
        while (index > 0)
        {
            int parent = (index - 1) >> 1;
            if (!IsHigherPriority(in entry, in _entries[parent]))
            {
                break;
            }

            this.Place(index, _entries[parent]);
            index = parent;
        }

        this.Place(index, entry);
    }

    // Lets the entry sink from the root.
    private void SiftDown(Entry entry)
    {
        int index = 0;
        int half = _count >> 1;

        while (index < half)
        {
            int child = (index << 1) + 1;
            int right = child + 1;
            if (right < _count && IsHigherPriority(in _entries[right], in _entries[child]))
            {
                child = right;
            }

            if (!IsHigherPriority(in _entries[child], in entry))
            {
                break;
            }

            this.Place(index, _entries[child]);
            index = child;
        }

        this.Place(index, entry);
    }

    private void Place(int index, Entry entry)
    {
        _entries[index] = entry;
        _positions[entry.Node] = index;
    }
}
