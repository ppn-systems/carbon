// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The built regions of one world: the bound, the regions players pin, the background builds and their stop.
/// </summary>
internal sealed class RiverRegionCache
{
    // Regions held beyond the pinned ones for unpinned lookups: sites resolved ahead of the players (ADR-114), villages
    // whose residents keep sampling tiles after everyone left, searches and admin commands.
    internal const int PinMargin = 64;

    // ADR-045: background builds running at once, so that new land never takes every processor from the tick.
    private const int MaxBuilds = 2;

    private readonly record struct CacheKey(int X, int Y);

    // A stream's latest prewarm rectangle, in regions (ADR-045 D7).
    private readonly record struct PinRect(int X0, int Y0, int X1, int Y1);

    // ADR-045 D7: the cache belongs to one network, so to one world. Two worlds never trim each other's regions.
    private readonly ConcurrentDictionary<CacheKey, Lazy<RiverRegion>> _regions = new();
    private readonly ConcurrentQueue<CacheKey> _regionOrder = new();

    // Regions within a stream's latest prewarm rectangle are pinned: trimming skips them, and the bound grows to hold them.
    private readonly Lock _pinGate = new();
    private readonly Dictionary<ulong, PinRect> _pins = [];

    // How many streams pin each region: the bound counts a region shared by several players once.
    private readonly Dictionary<CacheKey, int> _pinCounts = [];
    private int _pinnedRegions;

    // Regions Prewarm asked for that no thread builds yet, and the workers that build them. All under _pinGate. A queued
    // region is pinned and is in _regions: one nobody pins leaves both, one a caller asks for leaves the queue.
    private readonly Dictionary<CacheKey, Lazy<RiverRegion>> _queue = [];
    private readonly List<Task> _workers = [];
    private int _runningWorkers;
    private int _building;
    private int _stopped;

    private readonly RiverRegionBuilder _builder;
    private readonly int _maxCachedRegions;
    private readonly Action _throwIfStopped;
    private int _regionBuilds;

    /// <summary>Initializes a new instance of the <see cref="RiverRegionCache"/> class.</summary>
    /// <param name="builder">Builds a region that is not cached.</param>
    /// <param name="maxCachedRegions">Regions held when the pins do not ask for more.</param>
    public RiverRegionCache(RiverRegionBuilder builder, int maxCachedRegions)
    {
        _builder = builder;
        _maxCachedRegions = maxCachedRegions;
        _throwIfStopped = this.ThrowIfStopped;
    }

    /// <summary>Gets the number of regions built (tests: a cache hit builds none).</summary>
    internal int RegionBuilds => Volatile.Read(ref _regionBuilds);

    /// <summary>Gets the number of regions cached (tests: the bound and the pins).</summary>
    internal int CachedRegions => _regions.Count;

    /// <summary>Gets the number of background builds queued or running (tests).</summary>
    internal int PendingBuilds
    {
        get
        {
            lock (_pinGate)
            {
                return _queue.Count + _building;
            }
        }
    }

    /// <summary>Gets the number of background workers, each building one region at a time (tests).</summary>
    internal int RunningWorkers
    {
        get
        {
            lock (_pinGate)
            {
                return _runningWorkers;
            }
        }
    }

    /// <summary>Gets whether the region waits for a background worker (tests).</summary>
    internal bool IsQueued(int rx, int ry)
    {
        lock (_pinGate)
        {
            return _queue.ContainsKey(new CacheKey(rx, ry));
        }
    }

    /// <summary>Gets the region at (<paramref name="rx"/>, <paramref name="ry"/>), building it on this thread when it is not cached.</summary>
    /// <param name="rx">Region X.</param>
    /// <param name="ry">Region Y.</param>
    /// <returns>The region.</returns>
    public RiverRegion Get(int rx, int ry)
    {
        CacheKey key = new(rx, ry);
        if (_regions.TryGetValue(key, out Lazy<RiverRegion>? existing))
        {
            // The caller does not wait for a worker: it builds a queued region itself and takes it off the queue.
            if (!existing.IsValueCreated)
            {
                lock (_pinGate)
                {
                    _ = _queue.Remove(key);
                }
            }

            return existing.Value;
        }

        return this.GetOrRegisterRegionLazy(key, rx, ry).Value;
    }

    private Lazy<RiverRegion> GetOrRegisterRegionLazy(CacheKey key, int rx, int ry)
    {
        // The bound holds every pinned region plus a margin for those being streamed in.
        int bound = Math.Max(_maxCachedRegions, Volatile.Read(ref _pinnedRegions) + PinMargin);
        this.TrimRegions(key, bound);
        Lazy<RiverRegion> created = new(() => this.Build(rx, ry), LazyThreadSafetyMode.ExecutionAndPublication);
        Lazy<RiverRegion> active = _regions.GetOrAdd(key, created);
        if (ReferenceEquals(active, created))
        {
            _regionOrder.Enqueue(key);
        }

        return active;
    }

    /// <summary>
    /// Pins the regions of the rectangle for <paramref name="stream"/> and queues those not cached for the background
    /// workers, which build the ones nearest the middle of a pinning rectangle first.
    /// </summary>
    /// <param name="rx0">First region X.</param>
    /// <param name="ry0">First region Y.</param>
    /// <param name="rx1">Last region X.</param>
    /// <param name="ry1">Last region Y.</param>
    /// <param name="stream">Who the regions are pinned for.</param>
    public void Prewarm(int rx0, int ry0, int rx1, int ry1, ulong stream)
    {
        this.Pin(stream, new PinRect(rx0, ry0, rx1, ry1));
        if (Volatile.Read(ref _stopped) != 0)
        {
            return;
        }

        for (int ry = ry0; ry <= ry1; ry++)
        {
            for (int rx = rx0; rx <= rx1; rx++)
            {
                CacheKey key = new(rx, ry);
                if (_regions.ContainsKey(key))
                {
                    continue;
                }

                // Registered and queued in one step, so that a caller who finds it also finds it queued.
                lock (_pinGate)
                {
                    Lazy<RiverRegion> lazy = this.GetOrRegisterRegionLazy(key, rx, ry);
                    if (!lazy.IsValueCreated && Volatile.Read(ref _stopped) == 0)
                    {
                        _queue[key] = lazy;
                    }
                }
            }
        }

        // After the whole rectangle is queued, so that the first pick already sees the nearest region.
        this.StartWorkers();
    }

    /// <summary>Unpins the regions of <paramref name="stream"/> (a player left the world).</summary>
    /// <param name="stream">Whose pins to drop.</param>
    public void ReleaseStream(ulong stream)
    {
        lock (_pinGate)
        {
            if (_pins.Remove(stream, out PinRect old))
            {
                this.CountPinsLocked(old, -1);
                this.DropUnpinnedLocked();
            }
        }
    }

    /// <summary>
    /// ADR-045 D10: stops background builds on shutdown. Queued builds are dropped, running ones stop at their next
    /// check, and every worker is awaited, so none is left running or unobserved.
    /// </summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        Task[] pending;
        lock (_pinGate)
        {
            _ = Interlocked.Exchange(ref _stopped, 1);
            _queue.Clear();
            pending = [.. _workers];
        }

        try
        {
            return Task.WaitAll(pending, timeout);
        }
        catch (AggregateException)
        {
            // Waiting observed the failure, which only a fatal error can be: a worker catches every other.
            return true;
        }
    }

    private void Pin(ulong stream, PinRect rect)
    {
        lock (_pinGate)
        {
            if (_pins.TryGetValue(stream, out PinRect old))
            {
                if (old == rect)
                {
                    return;
                }

                this.CountPinsLocked(old, -1);
            }

            _pins[stream] = rect;
            this.CountPinsLocked(rect, 1);
            this.DropUnpinnedLocked();
        }
    }

    // Call under _pinGate. Only a queued region goes: one being built, by a worker or by a caller, stays cached.
    private void DropUnpinnedLocked()
    {
        bool dropped = false;
        foreach ((CacheKey key, _) in _queue)
        {
            if (!_pinCounts.ContainsKey(key))
            {
                _ = _queue.Remove(key);
                _ = _regions.TryRemove(key, out _);
                dropped = true;
            }
        }

        // Their places in the trim order go too, or a region queued again would be trimmed by its old age.
        for (int i = dropped ? _regionOrder.Count : 0; i > 0 && _regionOrder.TryDequeue(out CacheKey key); i--)
        {
            if (_regions.ContainsKey(key))
            {
                _regionOrder.Enqueue(key);
            }
        }
    }

    // Call under _pinGate.
    private void CountPinsLocked(PinRect rect, int change)
    {
        for (int y = rect.Y0; y <= rect.Y1; y++)
        {
            for (int x = rect.X0; x <= rect.X1; x++)
            {
                CacheKey key = new(x, y);
                int count = _pinCounts.GetValueOrDefault(key) + change;
                if (count == 0)
                {
                    _ = _pinCounts.Remove(key);
                }
                else
                {
                    _pinCounts[key] = count;
                }
            }
        }

        Volatile.Write(ref _pinnedRegions, _pinCounts.Count);
    }

    private bool IsPinned(CacheKey key)
    {
        lock (_pinGate)
        {
            return _pinCounts.ContainsKey(key);
        }
    }

    private void StartWorkers()
    {
        lock (_pinGate)
        {
            while (_runningWorkers < MaxBuilds && _runningWorkers < _queue.Count + _building)
            {
                _runningWorkers++;
                _ = _workers.RemoveAll(static worker => worker.IsCompleted);
                _workers.Add(Task.Run(this.Work));
            }
        }
    }

    // Builds queued regions one at a time until none waits.
    private void Work()
    {
        while (true)
        {
            Lazy<RiverRegion> next;
            lock (_pinGate)
            {
                if (!this.TryTakeNearestLocked(out next!))
                {
                    _runningWorkers--;
                    return;
                }

                _building++;
            }

            try
            {
                _ = next.Value;
            }
            catch (OperationCanceledException)
            {
                // Stopped under this build (ADR-045 D10).
            }
            catch (Exception failure) when (failure is not OutOfMemoryException)
            {
                // The region keeps its failure: the caller that asks for it meets the error.
            }
            finally
            {
                lock (_pinGate)
                {
                    _building--;
                }
            }
        }
    }

    // Call under _pinGate. Picked when a worker is free, not when queued: the players have moved since.
    private bool TryTakeNearestLocked(out Lazy<RiverRegion>? nearest)
    {
        CacheKey best = default;
        long bestDistance = long.MaxValue;
        nearest = null;
        foreach ((CacheKey key, Lazy<RiverRegion> lazy) in _queue)
        {
            long distance = this.DistanceToPinsLocked(key);
            if (distance < bestDistance)
            {
                (best, bestDistance, nearest) = (key, distance, lazy);
            }
        }

        return nearest is not null && _queue.Remove(best);
    }

    // Call under _pinGate. Squared distance to the middle of the nearest rectangle pinning the region, in half regions.
    private long DistanceToPinsLocked(CacheKey key)
    {
        long nearest = long.MaxValue - 1;
        foreach ((_, PinRect rect) in _pins)
        {
            if (key.X >= rect.X0 && key.X <= rect.X1 && key.Y >= rect.Y0 && key.Y <= rect.Y1)
            {
                long dx = (2L * key.X) - rect.X0 - rect.X1;
                long dy = (2L * key.Y) - rect.Y0 - rect.Y1;
                nearest = Math.Min(nearest, (dx * dx) + (dy * dy));
            }
        }

        return nearest;
    }

    // First in, first out, skipping pinned regions and the one being added. One insert may walk the whole queue: most of it
    // can be pinned, and a region build costs far more than the walk.
    private void TrimRegions(CacheKey keep, int max)
    {
        int guard = 0;
        int queued = _regionOrder.Count;
        while (_regions.Count >= max && guard < queued && _regionOrder.TryDequeue(out CacheKey oldest))
        {
            guard++;
            if (oldest == keep || this.IsPinned(oldest))
            {
                _regionOrder.Enqueue(oldest);
                continue;
            }

            _ = _regions.TryRemove(oldest, out _);
        }
    }

    private RiverRegion Build(int rx, int ry)
    {
        // ADR-045 D10: a build not started before shutdown is skipped; one running stops at its next check. The caller
        // waiting on it sees the cancellation, and only while the world is stopping.
        this.ThrowIfStopped();

        _ = Interlocked.Increment(ref _regionBuilds);
        return _builder.Build(rx, ry, _throwIfStopped);
    }

    private void ThrowIfStopped()
    {
        if (Volatile.Read(ref _stopped) != 0)
        {
            throw new OperationCanceledException("The river network was stopped.");
        }
    }
}
