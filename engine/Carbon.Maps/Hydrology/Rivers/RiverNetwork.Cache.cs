// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

internal sealed partial class RiverNetwork
{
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
    private void StartBuild(Lazy<RegionData> lazy)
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

    private RegionData GetRegion(int rx, int ry)
    {
        CacheKey key = new(rx, ry);
        if (_regions.TryGetValue(key, out Lazy<RegionData>? existing))
        {
            return existing.Value;
        }

        return this.GetOrRegisterRegionLazy(key, rx, ry).Value;
    }

    private Lazy<RegionData> GetOrRegisterRegionLazy(CacheKey key, int rx, int ry)
    {
        // The bound holds every pinned region plus a margin for those being streamed in.
        int bound = Math.Max(_maxCachedRegions, Volatile.Read(ref _pinnedRegions) + PinMargin);
        this.TrimRegions(key, bound);
        Lazy<RegionData> created = new(() => this.BuildRegion(rx, ry), LazyThreadSafetyMode.ExecutionAndPublication);
        Lazy<RegionData> active = _regions.GetOrAdd(key, created);
        if (ReferenceEquals(active, created))
        {
            _regionOrder.Enqueue(key);
        }

        return active;
    }

    private float[] GetBlock(int bx, int by)
    {
        CacheKey key = new(bx, by);
        if (_blocks.TryGetValue(key, out Lazy<float[]>? existing))
        {
            return existing.Value;
        }

        TrimCache(_blocks, _blockOrder, key, MaxCachedBlocks);
        Lazy<float[]> created = new(() => this.BuildBlock(bx, by), LazyThreadSafetyMode.ExecutionAndPublication);
        Lazy<float[]> active = _blocks.GetOrAdd(key, created);
        if (ReferenceEquals(active, created))
        {
            _blockOrder.Enqueue(key);
        }

        return active.Value;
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

    private float[] BuildBlock(int bx, int by)
    {
        float[] block = new float[BlockCells * BlockCells];
        for (int cy = 0; cy < BlockCells; cy++)
        {
            int wy = (((by * BlockCells) + cy) * Cell) + (Cell / 2);
            int row = cy * BlockCells;
            for (int cx = 0; cx < BlockCells; cx++)
            {
                int wx = (((bx * BlockCells) + cx) * Cell) + (Cell / 2);
                block[row + cx] = _relief.SampleRoutingElevation(wx, wy);
            }
        }

        return block;
    }

    private static void TrimCache<T>(
        ConcurrentDictionary<CacheKey, Lazy<T>> cache,
        ConcurrentQueue<CacheKey> order,
        CacheKey keep,
        int max)
    {
        int guard = 0;
        while (cache.Count >= max && guard < 8 && order.TryDequeue(out CacheKey oldest))
        {
            guard++;
            if (oldest == keep)
            {
                order.Enqueue(oldest);
                continue;
            }

            _ = cache.TryRemove(oldest, out _);
        }
    }

    // Helpers on the pool sample blocks from the last one while the caller's loop takes them from the first. The caller
    // never waits for a helper that has not started: it holds a region (and often a site) that every pool thread may be
    // waiting for, so waiting for the pool to run one more work item, as Parallel.For does, can deadlock.
    private StrongBox<int> PrefetchBlocks(int bx0, int by0, int bw, int count)
    {
        StrongBox<int> unclaimed = new(count);
        for (int helper = Math.Min(Environment.ProcessorCount, count) - 1; helper > 0; helper--)
        {
            _ = Task.Run(() =>
            {
                for (int i = Interlocked.Decrement(ref unclaimed.Value); i >= 0; i = Interlocked.Decrement(ref unclaimed.Value))
                {
                    _ = this.GetBlock(bx0 + (i % bw), by0 + (i / bw));
                }
            });
        }

        return unclaimed;
    }

    private void SampleGrid(int gx0, int gy0, int g, float[] destination)
    {
        int bx0 = DeterministicMath.FloorDiv(gx0, BlockCells);
        int by0 = DeterministicMath.FloorDiv(gy0, BlockCells);
        int bx1 = DeterministicMath.FloorDiv(gx0 + g - 1, BlockCells);
        int by1 = DeterministicMath.FloorDiv(gy0 + g - 1, BlockCells);

        int bw = bx1 - bx0 + 1;
        StrongBox<int> unclaimed = this.PrefetchBlocks(bx0, by0, bw, bw * (by1 - by0 + 1));

        for (int by = by0; by <= by1; by++)
        {
            for (int bx = bx0; bx <= bx1; bx++)
            {
                float[] block = this.GetBlock(bx, by);
                int cx0 = Math.Max(bx * BlockCells, gx0);
                int cx1 = Math.Min((bx + 1) * BlockCells, gx0 + g);
                int cy0 = Math.Max(by * BlockCells, gy0);
                int cy1 = Math.Min((by + 1) * BlockCells, gy0 + g);
                for (int cy = cy0; cy < cy1; cy++)
                {
                    int src = ((cy - (by * BlockCells)) * BlockCells) + (cx0 - (bx * BlockCells));
                    int dst = ((cy - gy0) * g) + (cx0 - gx0);
                    Array.Copy(block, src, destination, dst, cx1 - cx0);
                }
            }
        }

        // A helper that starts only now has nothing left to do.
        _ = Interlocked.Exchange(ref unclaimed.Value, 0);
    }
}
