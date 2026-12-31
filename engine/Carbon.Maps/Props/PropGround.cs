// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.Maps.Props;

/// <summary>What the ground of a tile offers a prop.</summary>
public readonly record struct PropGround
{
    /// <summary>Gets the biome of the terrain.</summary>
    public required BiomeKind Biome { get; init; }

    /// <summary>Gets the continuous terrain elevation [0..1].</summary>
    public required float Elevation { get; init; }

    /// <summary>Gets the continuous macro foliage density noise [0..1].</summary>
    public required float FoliageDensity { get; init; }

    /// <summary>Gets the continuous geological mineral vein noise [0..1].</summary>
    public required float MineralNoise { get; init; }

    /// <summary>Gets whether the tile is water or immediately adjacent to a river or ocean shore.</summary>
    public required bool IsNearWater { get; init; }

    /// <summary>Gets whether the tile is beside a road, bridge or cliff edge and props must stay clear.</summary>
    public bool KeepClear { get; init; }

    /// <summary>Gets the zone danger tier (1..3), which scales ore richness.</summary>
    public required byte ZoneTier { get; init; }
}
