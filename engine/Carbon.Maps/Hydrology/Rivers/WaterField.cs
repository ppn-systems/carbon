// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The two byte fields of one region's tiles and where they lie in the world. Only this type knows how a distance and a depth
/// are quantised; of two stamps on a tile the smaller distance and the greater depth win, so the order of stamping is free.
/// </summary>
internal readonly struct WaterField
{
    /// <summary>Distances from this many width-scaled tiles on are not stored.</summary>
    public const float MaxStampedDistance = 12.5f;

    private const float Quantum = 16f;

    private WaterField(int originX, int originY, byte[] distances, byte[] depths)
    {
        this.OriginX = originX;
        this.OriginY = originY;
        this.Distances = distances;
        this.Depths = depths;
    }

    /// <summary>Gets the world tile X of the first column.</summary>
    public int OriginX { get; }

    /// <summary>Gets the world tile Y of the first row.</summary>
    public int OriginY { get; }

    public byte[] Distances { get; }

    public byte[] Depths { get; }

    /// <summary>Creates the fields of a region no river or lake reaches yet.</summary>
    public static WaterField CreateDry(int originX, int originY)
    {
        byte[] distances = new byte[RiverNetwork.RegionSize * RiverNetwork.RegionSize];
        byte[] depths = new byte[RiverNetwork.RegionSize * RiverNetwork.RegionSize];
        Array.Fill(distances, RiverRegion.FarAway);
        return new WaterField(originX, originY, distances, depths);
    }

    /// <summary>Reads a stored distance; <see cref="float.MaxValue"/> where nothing was stored.</summary>
    public static float DistanceOf(byte stored) => stored == RiverRegion.FarAway ? float.MaxValue : stored / Quantum;

    /// <summary>Reads a stored depth.</summary>
    public static float DepthOf(byte stored) => stored * (WaterDepth.MaxInlandDepth / 255f);

    public void StoreDistance(int index, float distance)
    {
        if (distance >= MaxStampedDistance)
        {
            return;
        }

        byte q = (byte)(distance * Quantum);
        if (q < this.Distances[index])
        {
            this.Distances[index] = q;
        }
    }

    public void StoreDepth(int index, float depth)
    {
        byte q = (byte)(Math.Clamp(depth / WaterDepth.MaxInlandDepth, 0f, 1f) * 255f);
        if (q > this.Depths[index])
        {
            this.Depths[index] = q;
        }
    }

    /// <summary>Gets the tiles of the region within <paramref name="reach"/> of a world rectangle.</summary>
    public TileBox Clip(float loX, float hiX, float loY, float hiY, float reach) => new(
        Math.Max((int)MathF.Floor(loX - reach) - this.OriginX, 0),
        Math.Min((int)MathF.Ceiling(hiX + reach) - this.OriginX, RiverNetwork.RegionSize - 1),
        Math.Max((int)MathF.Floor(loY - reach) - this.OriginY, 0),
        Math.Min((int)MathF.Ceiling(hiY + reach) - this.OriginY, RiverNetwork.RegionSize - 1));
}
