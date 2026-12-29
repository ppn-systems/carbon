// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The chunks a stream is about to need, made from the seed alone on the background workers (ADR-214). The streamer takes a
/// finished one and applies the recorded changes itself; one that is not finished is made on the spot and never waited for.
/// At most <see cref="Capacity"/> are queued, being made or waiting to be taken. A buffer belongs to the worker that writes
/// it until it is finished, so none is recycled under its hand. The lock here is a leaf: workers take no world lock.
/// </summary>
internal sealed class ChunksAhead
{
    /// <summary>Chunks queued, being made and made but not yet taken, together.</summary>
    public const int Capacity = 512;

    private readonly Lock _gate = new();
    private readonly ProceduralWorldGenerator _generator;
    private readonly ResidentChunks _resident;
    private readonly ConcurrentQueue<Chunk2D> _pool;
    private readonly float _frequency;
    private readonly float _tileSize;
    private readonly Slot[] _slots = new Slot[Capacity];
    private readonly Dictionary<long, int> _at = new(Capacity);
    private readonly Stack<int> _free = new(Capacity);
    private readonly Dictionary<ulong, Square> _wanted = [];
    private readonly Action _makeOne;
    private long _sequence;
    private int _jobs;
    private int _queued;
    private int _oldest;
    private bool _stopped;

    public ChunksAhead(
        ProceduralWorldGenerator generator, ResidentChunks resident, ConcurrentQueue<Chunk2D> pool, float frequency, float tileSize)
    {
        _generator = generator;
        _resident = resident;
        _pool = pool;
        _frequency = frequency;
        _tileSize = tileSize;
        _makeOne = this.MakeOne;
        for (int i = Capacity - 1; i >= 0; i--)
        {
            _free.Push(i);
        }
    }

    private enum State : byte
    {
        Free,
        Queued,
        Making,
        Ready,
    }

    /// <summary>Gets the number of chunks queued, being made or waiting to be taken.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _at.Count;
            }
        }
    }

    /// <summary>Gets the number of chunks made and waiting to be taken (tests).</summary>
    internal int ReadyCount
    {
        get
        {
            lock (_gate)
            {
                int ready = 0;
                foreach (Slot slot in _slots)
                {
                    ready += slot.State == State.Ready ? 1 : 0;
                }

                return ready;
            }
        }
    }

    /// <summary>
    /// Queues the chunks within <paramref name="radius"/> of a centre that are neither resident nor queued, nearest ring
    /// first, and drops what <paramref name="stream"/> left behind that no other stream wants.
    /// </summary>
    public void Request(ulong stream, int centerX, int centerY, int radius)
    {
        int jobs = 0;
        lock (_gate)
        {
            if (_stopped)
            {
                return;
            }

            bool moved = _wanted.TryGetValue(stream, out Square before);
            _wanted[stream] = new Square(centerX, centerY, radius);
            if (moved)
            {
                this.DropUnwantedLocked(before);
            }

            for (int ring = 0; ring <= radius; ring++)
            {
                for (int y = -ring; y <= ring; y++)
                {
                    // The whole row at the top and bottom of a ring, the two ends of the others.
                    int step = Math.Abs(y) == ring ? 1 : Math.Max(1, 2 * ring);
                    for (int x = -ring; x <= ring; x += step)
                    {
                        this.QueueLocked(centerX + x, centerY + y);
                    }
                }
            }

            while (_jobs < SitePrewarmer.MaxWorkers && _jobs < _queued)
            {
                _jobs++;
                jobs++;
            }
        }

        for (int i = 0; i < jobs; i++)
        {
            _generator.RunAhead(_makeOne);
        }
    }

    /// <summary>
    /// Takes the chunk made for a coordinate that is about to be loaded, or <see langword="null"/> when none is finished.
    /// Either way the coordinate is no longer made ahead: the caller makes it now.
    /// </summary>
    public Chunk2D? Take(int chunkX, int chunkY)
    {
        lock (_gate)
        {
            if (!_at.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out int index))
            {
                return null;
            }

            Chunk2D? ready = _slots[index].State == State.Ready ? _slots[index].Chunk : null;
            this.ClearLocked(index);
            return ready;
        }
    }

    /// <summary>Forgets a stream and what only it wanted.</summary>
    public void Release(ulong stream)
    {
        lock (_gate)
        {
            if (_wanted.Remove(stream, out Square left))
            {
                this.DropUnwantedLocked(left);
            }
        }
    }

    /// <summary>Drops everything and takes no more. A running job recycles its own buffer when it finishes.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _stopped = true;
            _wanted.Clear();
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].State != State.Free)
                {
                    this.DropLocked(i);
                }
            }
        }
    }

    private void QueueLocked(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        if (_resident.TryGet(chunkX, chunkY, out _) || _at.ContainsKey(key) || (_free.Count == 0 && !this.TryDropOldestLocked()))
        {
            return;
        }

        int index = _free.Pop();
        _slots[index] = new Slot { Key = key, State = State.Queued, Sequence = _sequence++ };
        _at[key] = index;
        _queued++;
    }

    // Round the slots from where the last one was taken. One being made is left: its worker still writes it.
    private bool TryDropOldestLocked()
    {
        for (int i = 0; i < Capacity; i++)
        {
            int index = _oldest;
            _oldest = (_oldest + 1) % Capacity;
            if (_slots[index].State != State.Making)
            {
                this.DropLocked(index);
                return true;
            }
        }

        return false;
    }

    private void DropUnwantedLocked(Square left)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i].State == State.Free)
            {
                continue;
            }

            (int x, int y) = Chunk2D.UnpackKey(_slots[i].Key);
            if (left.Contains(x, y) && !this.IsWantedLocked(x, y))
            {
                this.DropLocked(i);
            }
        }
    }

    private bool IsWantedLocked(int chunkX, int chunkY)
    {
        foreach ((_, Square square) in _wanted)
        {
            if (square.Contains(chunkX, chunkY))
            {
                return true;
            }
        }

        return false;
    }

    private void DropLocked(int index)
    {
        if (_slots[index].State == State.Ready)
        {
            _pool.Enqueue(_slots[index].Chunk!);
        }

        this.ClearLocked(index);
    }

    private void ClearLocked(int index)
    {
        if (_slots[index].State == State.Queued)
        {
            _queued--;
        }

        _ = _at.Remove(_slots[index].Key);
        _slots[index] = default;
        _free.Push(index);
    }

    // One job makes one chunk and queues itself again while more wait, so sites and other work get between two chunks.
    private void MakeOne()
    {
        long key;
        Chunk2D chunk;
        lock (_gate)
        {
            int next = this.LongestQueuedLocked();
            if (next < 0)
            {
                _jobs--;
                return;
            }

            key = _slots[next].Key;
            (int x, int y) = Chunk2D.UnpackKey(key);
            chunk = _pool.TryDequeue(out Chunk2D? recycled) ? recycled : new Chunk2D(x, y);
            _slots[next].State = State.Making;
            _slots[next].Chunk = chunk;
            _queued--;
        }

        bool made = false;
        try
        {
            (int x, int y) = Chunk2D.UnpackKey(key);
            _generator.PopulateChunk(chunk, x, y, _frequency, _tileSize);
            made = true;
        }
        finally
        {
            lock (_gate)
            {
                // Not ours any more when it was taken or dropped while we wrote it: the buffer goes back to the pool.
                if (_at.TryGetValue(key, out int index) && ReferenceEquals(_slots[index].Chunk, chunk))
                {
                    if (made)
                    {
                        _slots[index].State = State.Ready;
                    }
                    else
                    {
                        this.ClearLocked(index);
                        _pool.Enqueue(chunk);
                    }
                }
                else
                {
                    _pool.Enqueue(chunk);
                }
            }

            _generator.RunAhead(_makeOne);
        }
    }

    private int LongestQueuedLocked()
    {
        int found = -1;
        for (int i = 0; _queued > 0 && i < _slots.Length; i++)
        {
            if (_slots[i].State == State.Queued && (found < 0 || _slots[i].Sequence < _slots[found].Sequence))
            {
                found = i;
            }
        }

        return found;
    }

    private struct Slot
    {
        public long Key;
        public long Sequence;
        public Chunk2D? Chunk;
        public State State;
    }

    private readonly record struct Square(int X, int Y, int Radius)
    {
        public bool Contains(int x, int y) => Math.Abs(x - this.X) <= this.Radius && Math.Abs(y - this.Y) <= this.Radius;
    }
}
