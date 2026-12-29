// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace Carbon.Simulation.Spatial;

/// <summary>
/// A value for each of some cells, by <see cref="CellCoord.HashKey"/>. The grid asks for cells far more often than anything
/// else in a tick: the key is spread already, so its upper bits are the place, and a cell that is not there lies next to it.
/// </summary>
/// <typeparam name="TValue">What is kept for a cell.</typeparam>
internal sealed class CellTable<TValue>
{
    // The key of a cell no position falls into, so it marks a free place.
    private static readonly ulong s_free = new CellCoord(int.MinValue, int.MinValue).HashKey;

    private Slot[] _slots;
    private int _shift;

    /// <summary>Initializes a new instance of the <see cref="CellTable{TValue}"/> class.</summary>
    /// <param name="capacity">Places to begin with, a power of two; it grows once half of them are taken.</param>
    public CellTable(int capacity) => this.MakeRoom(capacity);

    /// <summary>Gets how many cells have a value.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the value of a cell, if it has one.</summary>
    public bool TryGet(ulong key, [MaybeNullWhen(false)] out TValue value)
    {
        Slot[] slots = _slots;
        int mask = slots.Length - 1;
        for (int i = (int)(key >> _shift); ; i++)
        {
            ref readonly Slot slot = ref slots[i & mask];
            if (slot.Key == key)
            {
                value = slot.Value;
                return key != s_free;
            }

            if (slot.Key == s_free)
            {
                value = default;
                return false;
            }
        }
    }

    /// <summary>Gives a cell a value, in place of the one it may have.</summary>
    public void Set(ulong key, TValue value)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(key, s_free);
        int at = this.PlaceOf(key);
        if (_slots[at].Key == s_free)
        {
            if ((this.Count + 1) * 2 > _slots.Length)
            {
                this.Grow();
                at = this.PlaceOf(key);
            }

            this.Count++;
        }

        _slots[at] = new Slot(key, value);
    }

    /// <summary>Takes the value of a cell away, if it has one.</summary>
    public void Remove(ulong key)
    {
        int gap = this.PlaceOf(key);
        if (key == s_free || _slots[gap].Key == s_free)
        {
            return;
        }

        // The ones behind the gap that would no longer be found from their own place move into it.
        int mask = _slots.Length - 1;
        for (int i = (gap + 1) & mask; _slots[i].Key != s_free; i = (i + 1) & mask)
        {
            int home = (int)(_slots[i].Key >> _shift);
            if (((i - home) & mask) >= ((i - gap) & mask))
            {
                _slots[gap] = _slots[i];
                gap = i;
            }
        }

        _slots[gap] = new Slot(s_free, default!);
        this.Count--;
    }

    // Where a cell is, or the free place it would take.
    private int PlaceOf(ulong key)
    {
        int mask = _slots.Length - 1;
        int i = (int)(key >> _shift);
        while (_slots[i].Key != key && _slots[i].Key != s_free)
        {
            i = (i + 1) & mask;
        }

        return i;
    }

    private void Grow()
    {
        Slot[] old = _slots;
        this.MakeRoom(old.Length * 2);
        for (int i = 0; i < old.Length; i++)
        {
            if (old[i].Key != s_free)
            {
                _slots[this.PlaceOf(old[i].Key)] = old[i];
            }
        }
    }

    [MemberNotNull(nameof(_slots))]
    private void MakeRoom(int capacity)
    {
        _slots = new Slot[capacity];
        Array.Fill(_slots, new Slot(s_free, default!));
        _shift = 64 - BitOperations.Log2((uint)capacity);
    }

    private readonly record struct Slot(ulong Key, TValue Value);
}
