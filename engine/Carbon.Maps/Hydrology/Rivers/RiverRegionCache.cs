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

    // ADR-045 D10: background builds started by Prewarm, each observed; StopBackgroundBuilds waits for them.
    private readonly ConcurrentDictionary<Task, byte> _builds = new();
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

    /// <summary>Gets the number of background builds not finished yet (tests).</summary>
    internal int PendingBuilds => _builds.Count;

    /// <summary>Gets the region at (<paramref name="rx"/>, <paramref name="ry"/>), building it on this thread when it is not cached.</summary>
    /// <param name="rx">Region X.</param>
    /// <param name="ry">Region Y.</param>
    /// <returns>The region.</returns>
    public RiverRegion Get(int rx, int ry)
    {
        CacheKey key = new(rx, ry);
        if (_regions.TryGetValue(key, out Lazy<RiverRegion>? existing))
        {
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
    /// Pins the regions of the rectangle for <paramref name="stream"/> and starts building those not cached on the thread pool.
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

                Lazy<RiverRegion> lazy = this.GetOrRegisterRegionLazy(key, rx, ry);
                if (!lazy.IsValueCreated)
                {
                    this.StartBuild(lazy);
                }
            }
        }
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
            }
        }
    }

    /// <summary>
    /// ADR-045 D10: stops background builds on shutdown. Builds not started yet are skipped, running ones stop at their
    /// next check, and every one is awaited, so none is left running or unobserved.
    /// </summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        _ = Interlocked.Exchange(ref _stopped, 1);
        Task[] pending = [.. _builds.Keys];
        try
        {
            return Task.WaitAll(pending, timeout);
        }
        catch (AggregateException)
        {
            // A cancelled or failed build already ran its observing continuation; nothing is left unobserved.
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

    // Kept out of Prewarm: a lambda capturing a loop local makes the compiler allocate its closure at the top of every
    // loop iteration, including the common already-cached case. Here it is allocated only when a build actually starts.
    private void StartBuild(Lazy<RiverRegion> lazy)
    {
        Task build = Task.Run(() => _ = lazy.Value);
        _ = _builds.TryAdd(build, 0);
        _ = build.ContinueWith(
            static (t, state) =>
            {
                _ = t.Exception; // observed: a build stopped by StopBackgroundBuilds never surfaces as unobserved
                _ = ((ConcurrentDictionary<Task, byte>)state!).TryRemove(t, out _);
            },
            _builds,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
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
