// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Player-made changes per chunk (damaged props, structures), kept for every edited chunk whether it is
/// loaded or not, so edits survive eviction and can be saved or sent to clients. Reads are lock-free;
/// writers synchronise through the owning world's lock.
/// </summary>
public sealed class ChunkDeltaStore
{
    private readonly ConcurrentDictionary<long, ChunkDelta> _deltas = new();
    private readonly List<ChunkDelta> _bySlot = [];
    private readonly List<ulong> _dueByOrder = [];
    private readonly Lock _snapshotGate = new();
    private ChunkDelta[] _snapshot = [];
    private bool _snapshotStale;

    /// <summary>
    /// Gets a read-only span over every recorded delta. It is rebuilt on the first read after the set changed, so loading
    /// many rows copies the set once, and a published array is never written again.
    /// </summary>
    public ReadOnlySpan<ChunkDelta> All
    {
        get
        {
            if (Volatile.Read(ref _snapshotStale))
            {
                lock (_snapshotGate)
                {
                    if (_snapshotStale)
                    {
                        this.RebuildSnapshot();
                    }
                }
            }

            return Volatile.Read(ref _snapshot);
        }
    }

    /// <summary>Gets when props of each delta come back or grow, in world ticks. Read under the world lock.</summary>
    internal DueTimes Respawns { get; } = new();

    /// <summary>Gets when props of each delta come back by the real clock. Read under the world lock.</summary>
    internal DueTimes Restores { get; } = new();

    /// <summary>Gets the number of snapshots built so far (tests).</summary>
    internal int SnapshotBuilds { get; private set; }

    /// <summary>Gets the delta of a chunk.</summary>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    /// <param name="delta">The delta, when the chunk has been edited.</param>
    /// <returns><c>true</c> when the chunk has a delta.</returns>
    public bool TryGet(int chunkX, int chunkY, out ChunkDelta? delta) =>
        _deltas.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out delta);

    /// <summary>Gets the delta of a chunk, creating an empty one. Call under the world lock.</summary>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    /// <returns>The delta.</returns>
    internal ChunkDelta GetOrAdd(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        if (_deltas.TryGetValue(key, out ChunkDelta? existing))
        {
            return existing;
        }

        ChunkDelta created = new(chunkX, chunkY);
        if (_deltas.TryAdd(key, created))
        {
            this.Seat(created, _bySlot.Count);
            Volatile.Write(ref _snapshotStale, true);
            return created;
        }

        return _deltas[key];
    }

    /// <summary>Stores a delta, replacing any existing one. Call under the world lock.</summary>
    /// <param name="delta">The delta.</param>
    internal void Set(ChunkDelta delta)
    {
        int slot = _deltas.TryGetValue(delta.Key, out ChunkDelta? replaced) ? replaced.Slot : _bySlot.Count;
        _deltas[delta.Key] = delta;
        this.Seat(delta, slot);
        Volatile.Write(ref _snapshotStale, true);
    }

    /// <summary>
    /// Finds the deltas where something may be due, in the order of <see cref="All"/>. Call under the world lock.
    /// </summary>
    /// <param name="times"><see cref="Respawns"/> or <see cref="Restores"/>.</param>
    /// <param name="now">The time now, as <paramref name="times"/> keeps it.</param>
    /// <param name="due">Receives the deltas; what it held is cleared.</param>
    internal void CollectDue(DueTimes times, ulong now, List<ChunkDelta> due)
    {
        due.Clear();
        for (int slot = times.Next(0, now); slot >= 0; slot = times.Next(slot + 1, now))
        {
            due.Add(_bySlot[slot]);
        }

        if (due.Count < 2)
        {
            return;
        }

        // Reading All gives the deltas their order.
        _ = this.All;
        _dueByOrder.Clear();
        for (int i = 0; i < due.Count; i++)
        {
            _dueByOrder.Add(((ulong)due[i].Order << 32) | (uint)due[i].Slot);
        }

        Span<ulong> ordered = CollectionsMarshal.AsSpan(_dueByOrder);
        ordered.Sort();
        for (int i = 0; i < ordered.Length; i++)
        {
            due[i] = _bySlot[(int)(uint)ordered[i]];
        }
    }

    // Every delta has a place of its own for good; one that replaces another takes its place.
    private void Seat(ChunkDelta delta, int slot)
    {
        if (slot == _bySlot.Count)
        {
            _bySlot.Add(delta);
        }
        else
        {
            _bySlot[slot] = delta;
        }

        delta.Slot = slot;
        delta.Props.ReportTo(slot, this.Respawns, this.Restores);
    }

    // Call under _snapshotGate. The flag is cleared first, so a write during the copy marks the snapshot stale again.
    private void RebuildSnapshot()
    {
        this.SnapshotBuilds++;
        _ = Interlocked.Exchange(ref _snapshotStale, false);

        // Values is a consistent copy of the dictionary, safe against the writer on another thread.
        ChunkDelta[] all = [.. _deltas.Values];
        for (int i = 0; i < all.Length; i++)
        {
            all[i].Order = i;
        }

        Volatile.Write(ref _snapshot, all);
    }
}
