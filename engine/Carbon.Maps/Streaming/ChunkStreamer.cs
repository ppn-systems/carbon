// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Chunk residency: generates chunks on demand (re-applying recorded deltas), recycles far chunks through
/// an object pool and keeps lookups of resident chunks lock-free.
/// </summary>
internal sealed class ChunkStreamer
{
    private readonly IWorldGenerator _generator;
    private readonly ChunkDeltaStore _deltas;
    private readonly Lock _gate;
    private readonly float _frequency;
    private readonly float _tileSize;
    private readonly ConcurrentDictionary<long, Chunk2D> _active = new(ChunkKeyComparer.Instance);
    private readonly List<Chunk2D> _residentChunks = new(128);
    private readonly ConcurrentQueue<Chunk2D> _pool = new();
    private readonly List<long> _evictionBuffer = new();

    // The latest centre and eviction radius of every named stream (one per player on the server), under the lock.
    private readonly Dictionary<ulong, (int X, int Y, int Radius)> _keepers = new();
    private Chunk2D[] _activeSnapshot = [];

    /// <summary>Initializes a new instance of the <see cref="ChunkStreamer"/> class.</summary>
    /// <param name="generator">The world generator.</param>
    /// <param name="deltas">Recorded edits, applied to every chunk built.</param>
    /// <param name="gate">The world lock serialising creation, eviction and edits.</param>
    /// <param name="frequency">Macro noise frequency.</param>
    /// <param name="tileSize">World units per tile.</param>
    public ChunkStreamer(IWorldGenerator generator, ChunkDeltaStore deltas, Lock gate, float frequency, float tileSize)
    {
        _generator = generator;
        _deltas = deltas;
        _gate = gate;
        _frequency = frequency;
        _tileSize = tileSize;
    }

    /// <summary>Raised with a chunk's packed key when <see cref="Stream"/> evicts it, under the chunk lock.</summary>
    public event Action<long>? Evicted;

    /// <summary>Gets a zero-allocation read-only span over the currently resident chunks.</summary>
    public ReadOnlySpan<Chunk2D> Active => Volatile.Read(ref _activeSnapshot);

    /// <summary>Gets the number of resident chunks.</summary>
    public int ActiveCount => _active.Count;

    /// <summary>Gets the number of pooled chunks.</summary>
    public int PooledCount => _pool.Count;

    /// <summary>Gets the number of resident snapshots built so far (ALLOC-12 guard: one per streaming step).</summary>
    public int SnapshotBuilds { get; private set; }

    /// <summary>Gets a resident chunk without generating it.</summary>
    public bool TryGet(int chunkX, int chunkY, out Chunk2D? chunk) =>
        _active.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out chunk);

    /// <summary>Gets a resident chunk or generates it (recycling a pooled instance).</summary>
    public Chunk2D GetOrCreate(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        if (_active.TryGetValue(key, out Chunk2D? existing))
        {
            return existing;
        }

        lock (_gate)
        {
            Chunk2D chunk = this.GetOrCreateLocked(key, chunkX, chunkY, out bool created);
            if (created)
            {
                this.RebuildActiveSnapshotLocked();
            }

            return chunk;
        }
    }

    /// <summary>Regenerates a resident chunk atomically so readers never see a partially reset chunk. Call under the lock.</summary>
    public void RebuildIfResident(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        if (!_active.TryGetValue(key, out Chunk2D? previous))
        {
            return;
        }

        Chunk2D replacement = _pool.TryDequeue(out Chunk2D? recycled) ? recycled : new Chunk2D(chunkX, chunkY);
        this.Build(replacement, chunkX, chunkY);
        _active[key] = replacement;
        for (int i = 0; i < _residentChunks.Count; i++)
        {
            if (ReferenceEquals(_residentChunks[i], previous))
            {
                _residentChunks[i] = replacement;
                break;
            }
        }

        this.RebuildActiveSnapshotLocked();
    }

    /// <summary>
    /// Loads every chunk within <paramref name="loadRadius"/> and recycles those that neither this call nor any other
    /// stream still keeps: a chunk stays while it is within <paramref name="evictRadius"/> of this centre, or within the
    /// eviction radius of the latest centre of any stream other than 0 (each player on the server), until
    /// <see cref="Release"/>. Stream 0 (the client, one-off server calls) is not remembered.
    /// </summary>
    /// <param name="centerChunkX">Centre chunk X.</param>
    /// <param name="centerChunkY">Centre chunk Y.</param>
    /// <param name="loadRadius">Load radius in chunks.</param>
    /// <param name="evictRadius">Eviction radius in chunks.</param>
    /// <param name="stream">Who is streaming; 0 for an anonymous caller.</param>
    public void Stream(int centerChunkX, int centerChunkY, int loadRadius, int evictRadius, ulong stream = 0)
    {
        // ALLOC-12: the snapshot is rebuilt once per call, after the loads and the evictions, not once per loaded chunk.
        // Until then it lacks only the chunks loaded by this call; they are inside the load radius, so the eviction pass
        // below never needs them, and readers see them when the call returns.
        bool changed = false;
        for (int cy = centerChunkY - loadRadius; cy <= centerChunkY + loadRadius; cy++)
        {
            for (int cx = centerChunkX - loadRadius; cx <= centerChunkX + loadRadius; cx++)
            {
                long key = Chunk2D.PackKey(cx, cy);
                if (_active.ContainsKey(key))
                {
                    continue;
                }

                lock (_gate)
                {
                    _ = this.GetOrCreateLocked(key, cx, cy, out bool created);
                    changed |= created;
                }
            }
        }

        // Evicted chunks keep their edits in the delta store.
        lock (_gate)
        {
            if (stream != 0)
            {
                _keepers[stream] = (centerChunkX, centerChunkY, evictRadius);
            }

            // The snapshot holds every resident chunk except those loaded above: every other change to _active happens
            // under this lock and rebuilds it. Walking the array instead of the ConcurrentDictionary avoids allocating
            // an enumerator on every call, which runs for each player streaming update (audit round 2, PERF-4).
            _evictionBuffer.Clear();
            Chunk2D[] resident = _activeSnapshot;
            for (int i = 0; i < resident.Length; i++)
            {
                Chunk2D chunk = resident[i];
                if (Math.Max(Math.Abs(chunk.ChunkX - centerChunkX), Math.Abs(chunk.ChunkY - centerChunkY)) > evictRadius &&
                    !this.IsKeptLocked(chunk.ChunkX, chunk.ChunkY))
                {
                    _evictionBuffer.Add(chunk.Key);
                }
            }

            for (int i = 0; i < _evictionBuffer.Count; i++)
            {
                if (_active.TryRemove(_evictionBuffer[i], out Chunk2D? evicted))
                {
                    _ = _residentChunks.Remove(evicted);
                    _pool.Enqueue(evicted);
                    changed = true;
                    this.Evicted?.Invoke(_evictionBuffer[i]);
                }
            }

            if (changed)
            {
                this.RebuildActiveSnapshotLocked();
            }
        }
    }

    /// <summary>Forgets a stream's centre, so its chunks are evicted by the next streaming step (a player left).</summary>
    /// <param name="stream">The stream passed to <see cref="Stream"/>.</param>
    public void Release(ulong stream)
    {
        lock (_gate)
        {
            _ = _keepers.Remove(stream);
        }
    }

    // Call under the lock. Whether a remembered stream still keeps the chunk.
    private bool IsKeptLocked(int chunkX, int chunkY)
    {
        foreach ((int x, int y, int radius) in _keepers.Values)
        {
            if (Math.Max(Math.Abs(chunkX - x), Math.Abs(chunkY - y)) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    // Call under the lock. Publishes a fully built chunk to _active; the caller rebuilds the snapshot.
    private Chunk2D GetOrCreateLocked(long key, int chunkX, int chunkY, out bool created)
    {
        // Double-check: another thread may have created it while we waited for the lock.
        if (_active.TryGetValue(key, out Chunk2D? existing))
        {
            created = false;
            return existing;
        }

        Chunk2D chunk = _pool.TryDequeue(out Chunk2D? recycled) ? recycled : new Chunk2D(chunkX, chunkY);
        this.Build(chunk, chunkX, chunkY);

        // Publish only once fully populated, so readers never see a half-built chunk.
        _active[key] = chunk;
        _residentChunks.Add(chunk);
        created = true;
        return chunk;
    }

    private void RebuildActiveSnapshotLocked()
    {
        this.SnapshotBuilds++;
        int count = _residentChunks.Count;
        if (count == 0)
        {
            Volatile.Write(ref _activeSnapshot, []);
            return;
        }

        Chunk2D[] next = new Chunk2D[count];
        _residentChunks.CopyTo(next);
        Array.Sort(next, static (a, b) => a.ChunkY != b.ChunkY ? a.ChunkY.CompareTo(b.ChunkY) : a.ChunkX.CompareTo(b.ChunkX));
        Volatile.Write(ref _activeSnapshot, next);
    }

    private void Build(Chunk2D chunk, int chunkX, int chunkY)
    {
        _generator.PopulateChunk(chunk, chunkX, chunkY, _frequency, _tileSize);
        if (_deltas.TryGet(chunkX, chunkY, out ChunkDelta? delta) && delta != null)
        {
            delta.ApplyTo(chunk, _tileSize); // player-made changes on top of the deterministic baseline
        }
    }
}
