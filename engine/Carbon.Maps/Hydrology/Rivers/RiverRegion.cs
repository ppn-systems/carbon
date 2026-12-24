// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The water of one <see cref="RiverNetwork.RegionSize"/> region: per tile, the quantised distance to the nearest river or lake
/// (<see cref="FarAway"/> where there is none) and the depth of that water, and per coarse cell the distance to the coast.
/// </summary>
internal readonly record struct RiverRegion(byte[] DistanceField, byte[] DepthField, float[] CoastDistance)
{
    /// <summary>Distance field value of a tile no river or lake reaches.</summary>
    public const byte FarAway = 255;
}
