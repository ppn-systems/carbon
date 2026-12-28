// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Carbon.Simulation.Spatial;

/// <summary>
/// The cells each entity occupies, packed so that a wide query can test every entity with one vector comparison. An entry
/// that is freed is the next one taken: <see cref="CollectOverlapping"/> writes entities in entry order, and the order of
/// query results is simulation behaviour.
/// </summary>
internal sealed class CellBoundsTable
{
    private const int InitialCapacity = 2048;

    private readonly Stack<int> _free = new(1024);

    // Entry of an entity id plus one; zero while the id is not in the table.
    private int[] _entryOf = new int[InitialCapacity];

    // Whether an entity id occupies more than one cell. Few do, and a query over cells asks this of everything it finds.
    private bool[] _spansCells = new bool[InitialCapacity];
    private int[] _ids = new int[InitialCapacity];
    private CellBounds[] _bounds = new CellBounds[InitialCapacity];

    // Entries ever taken, freed ones included.
    private int _used;

    /// <summary>Gets how many entities are in the table.</summary>
    public int Count => _used - _free.Count;

    /// <summary>Gets the bounds of <paramref name="entityId"/>, if it is in the table.</summary>
    public bool TryGet(int entityId, out CellBounds bounds)
    {
        if ((uint)entityId < (uint)_entryOf.Length && _entryOf[entityId] is int entry and not 0)
        {
            bounds = _bounds[entry - 1];
            return true;
        }

        bounds = default;
        return false;
    }

    /// <summary>Gets the bounds of <paramref name="entityId"/>, which is in the table, if it occupies more than one cell.</summary>
    public bool TryGetSpanning(int entityId, out CellBounds bounds)
    {
        if (!_spansCells[entityId])
        {
            bounds = default;
            return false;
        }

        bounds = _bounds[_entryOf[entityId] - 1];
        return true;
    }

    /// <summary>Adds <paramref name="entityId"/> or replaces its bounds.</summary>
    public void Set(int entityId, in CellBounds bounds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entityId);
        if (entityId >= _entryOf.Length)
        {
            int length = Math.Max(entityId + 1, _entryOf.Length * 2);
            Array.Resize(ref _entryOf, length);
            Array.Resize(ref _spansCells, length);
        }

        int entry = _entryOf[entityId] - 1;
        if (entry < 0)
        {
            entry = this.TakeEntry();
            _entryOf[entityId] = entry + 1;
            _ids[entry] = entityId;
        }

        _bounds[entry] = bounds;
        _spansCells[entityId] = bounds.Min != bounds.Max;
    }

    /// <summary>Takes <paramref name="entityId"/> out of the table and gets the bounds it had.</summary>
    public bool Remove(int entityId, out CellBounds bounds)
    {
        if (!this.TryGet(entityId, out bounds))
        {
            return false;
        }

        int entry = _entryOf[entityId] - 1;
        _entryOf[entityId] = 0;
        _ids[entry] = -1;
        _free.Push(entry);
        return true;
    }

    /// <summary>
    /// Writes the entities whose bounds overlap <paramref name="region"/> until <paramref name="results"/> is full, and
    /// returns how many were written. Never inlined: its vectors would cost every small query of the caller.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public int CollectOverlapping(in CellBounds region, Span<int> results)
    {
        // Bounds as four lanes: Min.X, Min.Y, Max.X, Max.Y. They miss the region when a minimum lies above its maximum or
        // a maximum below its minimum; the other lanes are compared with a limit no value crosses.
        Vector128<int> highest = Vector128.Create(region.Max.X, region.Max.Y, int.MaxValue, int.MaxValue);
        Vector128<int> lowest = Vector128.Create(int.MinValue, int.MinValue, region.Min.X, region.Min.Y);
        ReadOnlySpan<Vector128<int>> bounds = MemoryMarshal.Cast<CellBounds, Vector128<int>>(_bounds.AsSpan(0, _used));
        ReadOnlySpan<int> ids = _ids.AsSpan(0, bounds.Length);
        int count = 0;
        for (int i = 0; i < bounds.Length; i++)
        {
            Vector128<int> misses = Vector128.GreaterThan(bounds[i], highest) | Vector128.LessThan(bounds[i], lowest);
            if (misses != Vector128<int>.Zero || ids[i] < 0)
            {
                continue;
            }

            if (count >= results.Length)
            {
                break;
            }

            results[count++] = ids[i];
        }

        return count;
    }

    private int TakeEntry()
    {
        if (_free.TryPop(out int freed))
        {
            return freed;
        }

        if (_used == _ids.Length)
        {
            Array.Resize(ref _ids, _used * 2);
            Array.Resize(ref _bounds, _used * 2);
        }

        return _used++;
    }
}
