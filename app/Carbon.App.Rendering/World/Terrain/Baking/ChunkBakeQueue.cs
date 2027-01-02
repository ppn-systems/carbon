// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.World.Terrain.Marks;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Terrain.Baking;

/// <summary>
/// What is to be baked and in which order. The chunks in a ring of one around the view are baked before they are seen,
/// those the walk leads to first, within a time budget per frame. A chunk in view without a mesh, one whose own tile
/// changed and one that has shown an old picture for half a second are baked at once. Needs no graphics device.
/// </summary>
internal sealed class ChunkBakeQueue
{
    /// <summary>The time a frame spends on bakes that could wait; at least one chunk is baked in a frame with work.</summary>
    public static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(2);

    /// <summary>The longest a mesh in view is drawn after a change it does not show.</summary>
    public static readonly TimeSpan LongestStale = TimeSpan.FromMilliseconds(500);

    private static readonly Comparison<ChunkBakeCandidate> s_order = ChunkBakeCandidate.Compare;

    private readonly TimeProvider _clock;
    private readonly Func<long, bool> _hasMesh;
    private readonly Func<long, bool> _isLoaded;
    private readonly StaleChunks _stale = new();
    private readonly WalkHeading _heading = new();
    private readonly List<ChunkBakeCandidate> _plan = new(32);
    private int _next;
    private long _frameStart;

    /// <summary>Gets whether the chunk last taken can wait for another frame.</summary>
    public bool CanWait { get; private set; }

    /// <summary>Gets whether the frame's time for bakes that could wait is not spent.</summary>
    public bool HasTime => _clock.GetElapsedTime(_frameStart) < Budget;

    /// <summary>Initializes a new instance of the <see cref="ChunkBakeQueue"/> class.</summary>
    /// <param name="clock">The clock the budget and the age of a change are read from.</param>
    /// <param name="hasMesh">Whether a chunk, by key, has a mesh.</param>
    /// <param name="isLoaded">Whether a chunk, by key, is loaded.</param>
    public ChunkBakeQueue(TimeProvider clock, Func<long, bool> hasMesh, Func<long, bool> isLoaded)
    {
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _hasMesh = hasMesh ?? throw new ArgumentNullException(nameof(hasMesh));
        _isLoaded = isLoaded ?? throw new ArgumentNullException(nameof(isLoaded));
    }

    /// <summary>A tile of this chunk changed: its mesh is out of date, and it goes before all that can wait.</summary>
    public void Changed(int chunkX, int chunkY) => this.Mark(Chunk2D.PackKey(chunkX, chunkY), ownTile: true);

    /// <summary>A neighbour this chunk's bake reads changed: its mesh follows within the budget.</summary>
    public void Outdated(int chunkX, int chunkY) => this.Mark(Chunk2D.PackKey(chunkX, chunkY), ownTile: false);

    /// <summary>The chunk was baked, or its mesh is gone.</summary>
    public void Forget(long key) => _stale.Forget(key);

    /// <summary>Drops every mark and the plan (every mesh is gone).</summary>
    public void Clear()
    {
        _stale.Clear();
        _heading.Reset();
        _plan.Clear();
        _next = 0;
    }

    /// <summary>Plans the frame's bakes for the chunks in view and the ring around them, and starts its budget.</summary>
    public void Plan(in ChunkRange seen)
    {
        _frameStart = _clock.GetTimestamp();
        _heading.Observe(seen.Centre);
        _plan.Clear();
        _next = 0;

        ChunkRange ring = seen.Grown(1);
        for (int y = ring.MinY; y <= ring.MaxY; y++)
        {
            for (int x = ring.MinX; x <= ring.MaxX; x++)
            {
                long key = Chunk2D.PackKey(x, y);
                if (_isLoaded(key) && this.Rank(key, x, y, seen.Contains(x, y)) is { } rank)
                {
                    Vector2 offset = new Vector2(x, y) - seen.Centre;
                    _plan.Add(new ChunkBakeCandidate(
                        rank.Urgency, -Vector2.Dot(offset, _heading.Direction), offset.LengthSquared(), new ChunkBake(key, rank.Reason)));
                }
            }
        }

        _plan.Sort(s_order);
    }

    /// <summary>Gets the next chunk to bake, until the plan is done or the budget is spent on what could wait.</summary>
    public bool TryTake(out ChunkBake bake)
    {
        bake = default;
        if (_next >= _plan.Count)
        {
            return false;
        }

        ChunkBakeCandidate candidate = _plan[_next];
        if (candidate.Urgency != ChunkBakeUrgency.Now && _next > 0 && !this.HasTime)
        {
            return false;
        }

        _next++;
        this.CanWait = candidate.Urgency != ChunkBakeUrgency.Now;
        bake = candidate.Bake;
        return true;
    }

    private void Mark(long key, bool ownTile)
    {
        if (_hasMesh(key))
        {
            _stale.Mark(key, ownTile, _clock.GetTimestamp());
        }
    }

    private (ChunkBakeUrgency Urgency, ChunkBakeReason Reason)? Rank(long key, int x, int y, bool inView)
    {
        if (!_hasMesh(key))
        {
            if (inView)
            {
                return (ChunkBakeUrgency.Now, ChunkBakeReason.Missing);
            }

            return this.NeighboursLoaded(x, y) ? (ChunkBakeUrgency.Ahead, ChunkBakeReason.Ahead) : null;
        }

        if (!_stale.TryGet(key, out StaleMark mark))
        {
            return null;
        }

        if (inView)
        {
            bool overdue = mark.OwnTile || _clock.GetElapsedTime(mark.Since) >= LongestStale;
            return (overdue ? ChunkBakeUrgency.Now : ChunkBakeUrgency.SeenStale, ChunkBakeReason.Stale);
        }

        return this.NeighboursLoaded(x, y)
            ? (mark.OwnTile ? ChunkBakeUrgency.ChangedAhead : ChunkBakeUrgency.StaleAhead, ChunkBakeReason.Stale)
            : null;
    }

    private bool NeighboursLoaded(int x, int y)
    {
        ChunkRange read = ChunkRange.Read(x, y);
        for (int ry = read.MinY; ry <= read.MaxY; ry++)
        {
            for (int rx = read.MinX; rx <= read.MaxX; rx++)
            {
                if (!_isLoaded(Chunk2D.PackKey(rx, ry)))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
