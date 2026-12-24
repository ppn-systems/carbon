// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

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
internal sealed class RiverNetwork : IRiverDistanceSource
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

    private const int MaxCachedRegions = 128;

    private readonly RiverRegionCache _regions;

    /// <summary>Initializes a new instance of the <see cref="RiverNetwork"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="relief">Terrain elevation used for routing at a world tile; must be deterministic.</param>
    public RiverNetwork(ulong seed, IRoutingTerrain relief)
        : this(seed, relief, MaxCachedRegions)
    {
    }

    /// <summary>Initializes a new instance with a region bound of <paramref name="maxCachedRegions"/> (tests).</summary>
    internal RiverNetwork(ulong seed, IRoutingTerrain relief, int maxCachedRegions) =>
        _regions = new RiverRegionCache(new RiverRegionBuilder(seed, new RoutingReliefBlocks(relief)), maxCachedRegions);

    /// <summary>Gets the cache of built regions (tests: builds, bound, pins and background builds).</summary>
    internal RiverRegionCache Regions => _regions;

    /// <inheritdoc/>
    public float GetDistance(int worldX, int worldY) =>
        this.GetDistance(worldX, worldY, out _);

    /// <inheritdoc/>
    public float GetDistance(int worldX, int worldY, out float waterDepth)
    {
        int rx = DeterministicMath.FloorDiv(worldX, RegionSize);
        int ry = DeterministicMath.FloorDiv(worldY, RegionSize);
        RiverRegion data = _regions.Get(rx, ry);
        int index = ((worldY - (ry * RegionSize)) * RegionSize) + (worldX - (rx * RegionSize));
        byte q = data.DistanceField[index];
        float distance = q == RiverRegion.FarAway ? float.MaxValue : q / RiverNetworkStamper.Quantum;
        waterDepth = distance <= WorldConstants.RiverChannel
            ? MathF.Max(data.DepthField[index] * (WaterDepth.MaxInlandDepth / 255f), WaterDepth.MinDepth)
            : 0f;
        return distance;
    }

    /// <inheritdoc/>
    public float GetCoastDistance(int worldX, int worldY)
    {
        int rx = DeterministicMath.FloorDiv(worldX, RegionSize);
        int ry = DeterministicMath.FloorDiv(worldY, RegionSize);
        float[] coast = _regions.Get(rx, ry).CoastDistance;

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
        int rx0 = DeterministicMath.FloorDiv(worldX - radiusTiles, RegionSize);
        int rx1 = DeterministicMath.FloorDiv(worldX + radiusTiles, RegionSize);
        int ry0 = DeterministicMath.FloorDiv(worldY - radiusTiles, RegionSize);
        int ry1 = DeterministicMath.FloorDiv(worldY + radiusTiles, RegionSize);
        _regions.Prewarm(rx0, ry0, rx1, ry1, stream);
    }

    /// <summary>Unpins the regions of <paramref name="stream"/> (a player left the world).</summary>
    public void ReleaseStream(ulong stream) => _regions.ReleaseStream(stream);

    /// <summary>
    /// ADR-045 D10: stops background builds on shutdown. Builds not started yet are skipped, running ones stop at their
    /// next check, and every one is awaited, so none is left running or unobserved.
    /// </summary>
    /// <param name="timeout">How long to wait for running builds.</param>
    /// <returns><see langword="true"/> if every build finished within <paramref name="timeout"/>.</returns>
    public bool StopBackgroundBuilds(TimeSpan timeout) => _regions.StopBackgroundBuilds(timeout);
}
