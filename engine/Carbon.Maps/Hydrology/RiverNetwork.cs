// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Hydrology;

/// <summary>
/// High-throughput, zero-LOH deterministic river, estuary, and lake network for an infinite world.
/// Uses coarse D8 flow routing over priority-flooded relief backed by shared pooled buffers.
/// </summary>
/// <remarks>
/// Per 512-tile region it stores, for every tile, the width-scaled distance to the nearest river or lake and the
/// depth of that water, plus a coarse distance-to-coast field the sea depth is read from (ADR-032). Rivers widen
/// with the number of springs upstream, are as deep as they are wide, and always end in the sea, in a lake or in
/// another river.
/// </remarks>
internal sealed partial class RiverNetwork : IRiverDistanceSource
{
    /// <summary>Region edge in tiles.</summary>
    public const int RegionSize = 512;

    /// <summary>Flow grid cell edge in tiles.</summary>
    public const int Cell = 16;

    /// <summary>Maximum river length in tiles.</summary>
    public const int MaxRiverLength = 896;

    /// <summary>One river source candidate per square of this many tiles.</summary>
    public const int SourceSpacing = 88;

    /// <summary>Relief below which a cell is sea: the river mouth.</summary>
    public const float SeaRelief = WorldConstants.SeaLevel;

    /// <summary>Relief band in which springs appear.</summary>
    public const float MinSourceRelief = 0.58f;

    /// <summary>Upper relief bound for springs.</summary>
    public const float MaxSourceRelief = 0.88f;

    internal const int CoastCellsPerSide = (RegionSize / Cell) + 2;

    private const byte FarAway = 255;
    private const int MaxCachedRegions = 128;

    // Regions held beyond the pinned ones, for those being streamed in around a moving player.
    private const int PinMargin = 16;
    private const int MaxCachedBlocks = 640;

    private const int EstuaryCells = 3;

    // Polyline pieces per cell-to-cell stretch of river.
    private const int CurveSteps = 6;

    private const int FillApron = 384;
    private const int BlockCells = 64;

    // Any cell the priority flood raised (by at least one FillEpsilon) is under the basin's spill level.
    private const float FloodedDepth = RiverNetworkRouting.FillEpsilon * 0.5f;

    // How many cells of a lake basin's shallow rim join the lake.
    private const int LakeRimCells = 2;
    private const int MaxLakeRadiusCells = 24;

    private readonly record struct RegionData(byte[] DistanceField, byte[] DepthField, float[] CoastDistance);

    private readonly record struct CacheKey(int X, int Y);

    // A stream's latest prewarm rectangle, in regions (ADR-045 D7).
    private readonly record struct PinRect(int X0, int Y0, int X1, int Y1)
    {
        public int Count => (this.X1 - this.X0 + 1) * (this.Y1 - this.Y0 + 1);

        public bool Contains(CacheKey key) => key.X >= this.X0 && key.X <= this.X1 && key.Y >= this.Y0 && key.Y <= this.Y1;
    }

    // ADR-045 D7: the caches belong to this network, so to one world. Two worlds never trim each other's regions.
    private readonly ConcurrentDictionary<CacheKey, Lazy<RegionData>> _regions = new();
    private readonly ConcurrentQueue<CacheKey> _regionOrder = new();
    private readonly ConcurrentDictionary<CacheKey, Lazy<float[]>> _blocks = new();
    private readonly ConcurrentQueue<CacheKey> _blockOrder = new();

    // Regions within a stream's latest prewarm rectangle are pinned: trimming skips them, and the bound grows to hold them.
    private readonly Lock _pinGate = new();
    private readonly Dictionary<ulong, PinRect> _pins = [];
    private int _pinnedRegions;

    // ADR-045 D10: background builds started by Prewarm, each observed; StopBackgroundBuilds waits for them.
    private readonly ConcurrentDictionary<Task, byte> _builds = new();
    private int _stopped;

    // Regions built per thread (ADR-045 D8 guards: a tick step after a prewarm builds none itself).
    private readonly ConcurrentDictionary<int, int> _regionBuildsByThread = new();

    private readonly ulong _seed;
    private readonly int _maxCachedRegions;
    private int _regionBuilds;
    private readonly IRoutingTerrain _relief;
    private readonly SimplexNoise2D _shoreWarp;

    /// <summary>Initializes a new instance of the <see cref="RiverNetwork"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="relief">Terrain elevation used for routing at a world tile; must be deterministic.</param>
    public RiverNetwork(ulong seed, IRoutingTerrain relief)
        : this(seed, relief, MaxCachedRegions)
    {
    }

    /// <summary>Initializes a new instance with a region bound of <paramref name="maxCachedRegions"/> (tests).</summary>
    internal RiverNetwork(ulong seed, IRoutingTerrain relief, int maxCachedRegions)
    {
        _maxCachedRegions = maxCachedRegions;
        _seed = seed;
        _relief = relief ?? throw new ArgumentNullException(nameof(relief));
        _shoreWarp = new SimplexNoise2D(seed ^ 0x6C8E9CF570932BD5UL);
    }

    /// <summary>Gets the number of regions this network has built (tests: a cache hit builds none).</summary>
    internal int RegionBuilds => Volatile.Read(ref _regionBuilds);

    /// <summary>Gets the number of regions this network built on the calling thread (tests).</summary>
    internal int RegionBuildsOnThisThread => _regionBuildsByThread.GetValueOrDefault(Environment.CurrentManagedThreadId);

    /// <summary>Gets the number of regions cached (tests: the bound and the pins).</summary>
    internal int CachedRegions => _regions.Count;

    /// <summary>Gets the number of background builds not finished yet (tests).</summary>
    internal int PendingBuilds => _builds.Count;

    /// <inheritdoc/>
    public float GetDistance(int worldX, int worldY) =>
        this.GetDistance(worldX, worldY, out _);

    /// <inheritdoc/>
    public float GetDistance(int worldX, int worldY, out float waterDepth)
    {
        int rx = RiverNetworkRouting.FloorDiv(worldX, RegionSize);
        int ry = RiverNetworkRouting.FloorDiv(worldY, RegionSize);
        RegionData data = this.GetRegion(rx, ry);
        int index = ((worldY - (ry * RegionSize)) * RegionSize) + (worldX - (rx * RegionSize));
        byte q = data.DistanceField[index];
        float distance = q == FarAway ? float.MaxValue : q / RiverNetworkStamper.Quantum;
        waterDepth = distance <= WorldConstants.RiverChannel
            ? MathF.Max(data.DepthField[index] * (WaterDepth.MaxInlandDepth / 255f), WaterDepth.MinDepth)
            : 0f;
        return distance;
    }

    /// <inheritdoc/>
    public float GetCoastDistance(int worldX, int worldY)
    {
        int rx = RiverNetworkRouting.FloorDiv(worldX, RegionSize);
        int ry = RiverNetworkRouting.FloorDiv(worldY, RegionSize);
        float[] coast = this.GetRegion(rx, ry).CoastDistance;

        // Cell c (relative to the region, starting one cell before it) is centred on tile (c - 1) * Cell + Cell / 2.
        float u = ((worldX - (rx * RegionSize) + 0.5f - (Cell * 0.5f)) / Cell) + 1f;
        float v = ((worldY - (ry * RegionSize) + 0.5f - (Cell * 0.5f)) / Cell) + 1f;
        int cx = Math.Clamp((int)MathF.Floor(u), 0, CoastCellsPerSide - 2);
        int cy = Math.Clamp((int)MathF.Floor(v), 0, CoastCellsPerSide - 2);
        float fx = Math.Clamp(u - cx, 0f, 1f);
        float fy = Math.Clamp(v - cy, 0f, 1f);
        int i = (cy * CoastCellsPerSide) + cx;
        float top = coast[i] + ((coast[i + 1] - coast[i]) * fx);
        float bottom = coast[i + CoastCellsPerSide] + ((coast[i + CoastCellsPerSide + 1] - coast[i + CoastCellsPerSide]) * fx);

        // Distances run between cell centres; the coast itself lies about half a cell out from the last land centre.
        return MathF.Max(top + ((bottom - top) * fy) - (Cell * 0.5f), 0f);
    }

    /// <summary>
    /// Starts building every region within <paramref name="radiusTiles"/> on the thread pool if not already cached, and
    /// pins them for <paramref name="stream"/> (one per player on the server) until its next prewarm moves elsewhere or
    /// <see cref="ReleaseStream"/> drops it.
    /// </summary>
    public void Prewarm(int worldX, int worldY, int radiusTiles, ulong stream = 0)
    {
        int rx0 = RiverNetworkRouting.FloorDiv(worldX - radiusTiles, RegionSize);
        int rx1 = RiverNetworkRouting.FloorDiv(worldX + radiusTiles, RegionSize);
        int ry0 = RiverNetworkRouting.FloorDiv(worldY - radiusTiles, RegionSize);
        int ry1 = RiverNetworkRouting.FloorDiv(worldY + radiusTiles, RegionSize);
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

                Lazy<RegionData> lazy = this.GetOrRegisterRegionLazy(key, rx, ry);
                if (!lazy.IsValueCreated)
                {
                    this.StartBuild(lazy);
                }
            }
        }
    }

    /// <summary>Unpins the regions of <paramref name="stream"/> (a player left the world).</summary>
    public void ReleaseStream(ulong stream)
    {
        lock (_pinGate)
        {
            if (_pins.Remove(stream, out PinRect old))
            {
                _pinnedRegions -= old.Count;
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

    private void ThrowIfStopped()
    {
        if (Volatile.Read(ref _stopped) != 0)
        {
            throw new OperationCanceledException("The river network was stopped.");
        }
    }
}
