// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The routing relief of one world, sampled per flow cell and cached in square blocks that neighbouring regions share.
/// </summary>
internal sealed class RoutingReliefBlocks
{
    private const int MaxCachedBlocks = 640;
    private const int BlockCells = 64;

    private readonly record struct CacheKey(int X, int Y);

    // ADR-045 D7: the cache belongs to one network, so to one world. Two worlds never trim each other's blocks.
    private readonly ConcurrentDictionary<CacheKey, Lazy<float[]>> _blocks = new();
    private readonly ConcurrentQueue<CacheKey> _blockOrder = new();

    private readonly IRoutingTerrain _relief;

    /// <summary>Initializes a new instance of the <see cref="RoutingReliefBlocks"/> class.</summary>
    /// <param name="relief">Terrain elevation used for routing at a world tile; must be deterministic.</param>
    public RoutingReliefBlocks(IRoutingTerrain relief) => _relief = relief ?? throw new ArgumentNullException(nameof(relief));

    /// <summary>Copies the relief of a square of <paramref name="g"/> routing cells into <paramref name="destination"/>.</summary>
    /// <param name="gx0">First cell X.</param>
    /// <param name="gy0">First cell Y.</param>
    /// <param name="g">Cells per side.</param>
    /// <param name="destination">Row-major grid of at least <paramref name="g"/> squared values.</param>
    public void SampleGrid(int gx0, int gy0, int g, float[] destination)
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

    private float[] BuildBlock(int bx, int by)
    {
        float[] block = new float[BlockCells * BlockCells];
        for (int cy = 0; cy < BlockCells; cy++)
        {
            int wy = (((by * BlockCells) + cy) * RiverNetwork.Cell) + (RiverNetwork.Cell / 2);
            int row = cy * BlockCells;
            for (int cx = 0; cx < BlockCells; cx++)
            {
                int wx = (((bx * BlockCells) + cx) * RiverNetwork.Cell) + (RiverNetwork.Cell / 2);
                block[row + cx] = _relief.SampleRoutingElevation(wx, wy);
            }
        }

        return block;
    }

    private static void TrimCache(
        ConcurrentDictionary<CacheKey, Lazy<float[]>> cache,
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
}
