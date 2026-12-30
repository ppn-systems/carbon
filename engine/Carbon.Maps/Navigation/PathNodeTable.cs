// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Navigation;

/// <summary>
/// The nodes one search has seen, found by their tile. A fixed pool and an open-addressed hash table whose slots are stamped
/// with the search, so a new search forgets the last one without clearing.
/// </summary>
internal sealed class PathNodeTable
{
    private readonly PathNode[] _nodes;
    private readonly long[] _keys;
    private readonly int[] _nodeIndex;
    private readonly int[] _stamp;
    private readonly int _hashMask;

    private int _currentStamp;
    private int _count;

    public PathNodeTable(int capacity)
    {
        _nodes = new PathNode[capacity];

        int hashCapacity = (int)BitOperations.RoundUpToPowerOf2((uint)capacity * 4U);
        _keys = new long[hashCapacity];
        _nodeIndex = new int[hashCapacity];
        _stamp = new int[hashCapacity];
        _hashMask = hashCapacity - 1;
    }

    public ref PathNode this[int index] => ref _nodes[index];

    /// <summary>Forgets every node: the next search starts empty.</summary>
    public void Reset()
    {
        _count = 0;
        if (_currentStamp == int.MaxValue)
        {
            Array.Clear(_stamp);
            _currentStamp = 1;
        }
        else
        {
            _currentStamp++;
        }
    }

    /// <summary>
    /// Gets the node of a tile, creating it unreached (infinite cost, no parent) when the search has not seen it.
    /// </summary>
    /// <returns><see langword="false"/> when the tile is new and the pool is full.</returns>
    public bool TryGetOrCreate(int x, int y, out int index)
    {
        long key = TileKey.Pack(x, y);
        int slot = (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> 32) & _hashMask;

        while (true)
        {
            if (_stamp[slot] != _currentStamp)
            {
                if (_count >= _nodes.Length)
                {
                    index = -1;
                    return false;
                }

                index = _count++;
                _stamp[slot] = _currentStamp;
                _keys[slot] = key;
                _nodeIndex[slot] = index;
                _nodes[index] = new PathNode
                {
                    X = x,
                    Y = y,
                    ParentIndex = -1,
                    G = float.PositiveInfinity,
                    H = 0f,
                    Closed = false
                };
                return true;
            }

            if (_keys[slot] == key)
            {
                index = _nodeIndex[slot];
                return true;
            }

            slot = (slot + 1) & _hashMask;
        }
    }
}
