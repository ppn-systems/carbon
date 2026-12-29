// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Chunk residency: generates chunks on demand (re-applying recorded deltas), recycles far chunks through
/// an object pool and keeps lookups of resident chunks lock-free.
/// </summary>
public sealed class ChunkStreamer
{
    private static readonly Comparison<Chunk2D> s_rowMajor =
        static (a, b) => a.ChunkY != b.ChunkY ? a.ChunkY.CompareTo(b.ChunkY) : a.ChunkX.CompareTo(b.ChunkX);

    private readonly IWorldGenerator _generator;
    private readonly ChunkDeltaStore _deltas;
    private readonly Lock _gate;
    private readonly float _frequency;
    private readonly float _tileSize;
    private readonly ResidentChunks _active = new();
    private readonly List<Resident> _residents = new(128);
    private readonly ConcurrentQueue<Chunk2D> _pool = new();
    private readonly List<Chunk2D> _evictionBuffer = new();

    // The latest centre and eviction radius of every named stream (one per player on the server), under the lock.
    private readonly Dictionary<ulong, (int X, int Y, int Radius)> _keepers = new();
    private Chunk2D[] _activeSnapshot = [];
    private bool _snapshotStale;
    private int _residencyRevision;
    private readonly ChunksAhead? _ahead;

    /// <summary>Initializes a new instance of the <see cref="ChunkStreamer"/> class.</summary>
    /// <param name="generator">The world generator.</param>
    /// <param name="deltas">Recorded edits, applied to every chunk built.</param>
    /// <param name="gate">The world lock serialising creation, eviction and edits.</param>
    /// <param name="frequency">Macro noise frequency.</param>
    /// <param name="tileSize">World units per tile.</param>
    internal ChunkStreamer(IWorldGenerator generator, ChunkDeltaStore deltas, Lock gate, float frequency, float tileSize)
    {
        _generator = generator;
        _deltas = deltas;
        _gate = gate;
        _frequency = frequency;
        _tileSize = tileSize;
        _ahead = generator is ProceduralWorldGenerator procedural
            ? new ChunksAhead(procedural, _active, _pool, frequency, tileSize)
            : null;
    }

    /// <summary>Gets what is made ahead of the streams, or <see langword="null"/> for a generator without workers.</summary>
    internal ChunksAhead? Ahead => _ahead;

    /// <summary>
    /// Raised with a chunk's packed key (<see cref="Chunk2D.PackKey"/>) when streaming evicts it, on the streaming thread
    /// and under the chunk lock, so per-chunk caches can end with the chunk (ALLOC-7).
    /// </summary>
    public event Action<long>? Evicted;

    /// <summary>
    /// Gets a read-only span over the currently resident chunks, sorted by row then column. It is rebuilt on the first read
    /// after the resident set changed (the server never reads it), and a published array is never written again.
    /// </summary>
    public ReadOnlySpan<Chunk2D> Active
    {
        get
        {
            if (Volatile.Read(ref _snapshotStale))
            {
                lock (_gate)
                {
                    if (_snapshotStale)
                    {
                        this.RebuildActiveSnapshotLocked();
                    }
                }
            }

            return Volatile.Read(ref _activeSnapshot);
        }
    }

    /// <summary>Gets a number that changes when a chunk is loaded or evicted, so a cache over the resident set knows to read it again.</summary>
    public int ResidencyRevision => Volatile.Read(ref _residencyRevision);

    /// <summary>Gets the number of resident chunks.</summary>
    public int ActiveCount => _active.Count;

    /// <summary>Gets the number of pooled chunks.</summary>
    public int PooledCount => _pool.Count;

    /// <summary>Gets the number of resident snapshots built so far (ALLOC-12 guard: at most one per change that is read).</summary>
    internal int SnapshotBuilds { get; private set; }

    /// <summary>Gets a resident chunk without generating it.</summary>
    public bool TryGet(int chunkX, int chunkY, out Chunk2D? chunk) =>
        _active.TryGet(chunkX, chunkY, out chunk);

    /// <summary>Gets a resident chunk or generates it (recycling a pooled instance).</summary>
    public Chunk2D GetOrCreate(int chunkX, int chunkY)
    {
        if (_active.TryGet(chunkX, chunkY, out Chunk2D? existing))
        {
            return existing;
        }

        lock (_gate)
        {
            Chunk2D chunk = this.GetOrCreateLocked(chunkX, chunkY, out bool created);
            if (created)
            {
                this.MarkResidencyChangedLocked();
            }

            return chunk;
        }
    }

    /// <summary>
    /// Gets the tile at the world coordinate, loading its chunk if it is not resident. <see cref="TileGround.PeekTile"/>
    /// reads a tile and loads nothing.
    /// </summary>
    public MapTile LoadTile(int worldTileX, int worldTileY)
    {
        (int cx, int cy, int lx, int ly) = ChunkTile.Of(worldTileX, worldTileY);
        return this.GetOrCreate(cx, cy).GetTile(lx, ly);
    }

    /// <summary>
    /// Gets the chunk of a tile, loading it, and where the tile's prop stands in it, or -1. Call under the chunk lock,
    /// which eviction and recycling also take, so the chunk stays that of the tile while it is held (TS-6).
    /// </summary>
    internal int FindPropLocked(in ChunkTile at, out Chunk2D chunk)
    {
        chunk = this.GetOrCreate(at.ChunkX, at.ChunkY);
        return chunk.Props.FindIndexAt(at.LocalX, at.LocalY);
    }

    /// <summary>
    /// Puts the recorded changes of a resident chunk into effect again: a copy of the ground and props the seed made takes
    /// them and replaces the chunk whole, so readers never see it half changed. Nothing is generated. Call under the lock.
    /// </summary>
    internal void RebuildIfResident(int chunkX, int chunkY)
    {
        if (!_active.TryGet(chunkX, chunkY, out Chunk2D? previous))
        {
            return;
        }

        Chunk2D replacement = _pool.TryDequeue(out Chunk2D? recycled) ? recycled : new Chunk2D(chunkX, chunkY);
        replacement.CopyMadeFrom(previous);
        this.ApplyDelta(replacement, chunkX, chunkY);
        _active.Put(replacement);
        Span<Resident> residents = CollectionsMarshal.AsSpan(_residents);
        for (int i = 0; i < residents.Length; i++)
        {
            if (ReferenceEquals(residents[i].Chunk, previous))
            {
                residents[i].Chunk = replacement;
                break;
            }
        }

        Volatile.Write(ref _snapshotStale, true);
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
    internal void Stream(int centerChunkX, int centerChunkY, int loadRadius, int evictRadius, ulong stream = 0)
    {
        // Only the chunks resident before this call can be evicted by it; the ones loaded below join the end of the list.
        int before;
        lock (_gate)
        {
            before = _residents.Count;
        }

        bool changed = false;
        for (int cy = centerChunkY - loadRadius; cy <= centerChunkY + loadRadius; cy++)
        {
            for (int cx = centerChunkX - loadRadius; cx <= centerChunkX + loadRadius; cx++)
            {
                if (_active.TryGet(cx, cy, out _))
                {
                    continue;
                }

                lock (_gate)
                {
                    _ = this.GetOrCreateLocked(cx, cy, out bool created);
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

            // One pass that closes the gaps left by evicted chunks; their order in this list means nothing.
            _evictionBuffer.Clear();
            int kept = 0;
            Span<Resident> residents = CollectionsMarshal.AsSpan(_residents);
            for (int i = 0; i < residents.Length; i++)
            {
                ref Resident resident = ref residents[i];
                Chunk2D chunk = resident.Chunk;
                if (i < before &&
                    Math.Max(Math.Abs(chunk.ChunkX - centerChunkX), Math.Abs(chunk.ChunkY - centerChunkY)) > evictRadius &&
                    !this.IsKeptLocked(chunk, ref resident.LastKeeper))
                {
                    _evictionBuffer.Add(chunk);
                }
                else
                {
                    residents[kept++] = resident;
                }
            }

            _residents.RemoveRange(kept, _residents.Count - kept);

            // Evicted (and pooled) row by row, the order of the resident snapshot.
            _evictionBuffer.Sort(s_rowMajor);
            for (int i = 0; i < _evictionBuffer.Count; i++)
            {
                Chunk2D evicted = _evictionBuffer[i];
                if (_active.Remove(evicted))
                {
                    _pool.Enqueue(evicted);
                    changed = true;
                    this.Evicted?.Invoke(evicted.Key);
                }
            }

            if (changed)
            {
                this.MarkResidencyChangedLocked();
            }
        }
    }

    /// <summary>Forgets a stream's centre, so its chunks are evicted by the next streaming step (a player left).</summary>
    /// <param name="stream">The stream passed to <see cref="Stream"/>.</param>
    internal void Release(ulong stream)
    {
        _ahead?.Release(stream);
        lock (_gate)
        {
            _ = _keepers.Remove(stream);
        }
    }

    // Call under the lock, after the resident set changed; the snapshot is stale before anybody sees the new number.
    private void MarkResidencyChangedLocked()
    {
        Volatile.Write(ref _snapshotStale, true);
        Volatile.Write(ref _residencyRevision, _residencyRevision + 1);
    }

    // Call under the lock. Whether a remembered stream still keeps the chunk. The stream that kept it last is asked first:
    // it is checked against its latest centre like any other, so a stale hint only costs the full search.
    private bool IsKeptLocked(Chunk2D chunk, ref ulong hint)
    {
        if (_keepers.TryGetValue(hint, out (int X, int Y, int Radius) last) && Keeps(last, chunk))
        {
            return true;
        }

        foreach ((ulong stream, (int X, int Y, int Radius) keeper) in _keepers)
        {
            if (Keeps(keeper, chunk))
            {
                hint = stream;
                return true;
            }
        }

        return false;
    }

    private static bool Keeps((int X, int Y, int Radius) keeper, Chunk2D chunk) =>
        Math.Max(Math.Abs(chunk.ChunkX - keeper.X), Math.Abs(chunk.ChunkY - keeper.Y)) <= keeper.Radius;

    // Call under the lock. Publishes a fully built chunk to _active; the caller rebuilds the snapshot.
    private Chunk2D GetOrCreateLocked(int chunkX, int chunkY, out bool created)
    {
        // Double-check: another thread may have created it while we waited for the lock.
        if (_active.TryGet(chunkX, chunkY, out Chunk2D? existing))
        {
            created = false;
            return existing;
        }

        // One made ahead holds what the seed makes; the recorded changes are applied here, under the lock (ADR-214).
        Chunk2D? chunk = _ahead?.Take(chunkX, chunkY);
        if (chunk is null)
        {
            chunk = _pool.TryDequeue(out Chunk2D? recycled) ? recycled : new Chunk2D(chunkX, chunkY);
            this.Build(chunk, chunkX, chunkY);
        }
        else
        {
            this.ApplyDelta(chunk, chunkX, chunkY);
        }

        // Publish only once fully populated, so readers never see a half-built chunk.
        _active.Put(chunk);
        _residents.Add(new Resident { Chunk = chunk });
        created = true;
        return chunk;
    }

    private void RebuildActiveSnapshotLocked()
    {
        this.SnapshotBuilds++;
        Chunk2D[] next = new Chunk2D[_residents.Count];
        for (int i = 0; i < next.Length; i++)
        {
            next[i] = _residents[i].Chunk;
        }

        Array.Sort(next, s_rowMajor);
        Volatile.Write(ref _activeSnapshot, next);
        Volatile.Write(ref _snapshotStale, false);
    }

    private void Build(Chunk2D chunk, int chunkX, int chunkY)
    {
        _generator.PopulateChunk(chunk, chunkX, chunkY, _frequency, _tileSize);
        this.ApplyDelta(chunk, chunkX, chunkY);
    }

    // The chunk holds what the seed makes of it, and nothing else yet.
    private void ApplyDelta(Chunk2D chunk, int chunkX, int chunkY)
    {
        chunk.Props.Seal();
        if (_deltas.TryGet(chunkX, chunkY, out ChunkDelta? delta) && delta != null)
        {
            delta.ApplyTo(chunk, _tileSize); // player-made changes on top of the deterministic baseline
        }
    }

    // A resident chunk and the stream last found keeping it: only a shortcut, always checked (0 = none).
    private struct Resident
    {
        public Chunk2D Chunk;
        public ulong LastKeeper;
    }
}
