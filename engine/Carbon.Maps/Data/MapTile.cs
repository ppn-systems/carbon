// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Maps.Biomes;

namespace Carbon.Maps.Data;

/// <summary>
/// Unmanaged 2D map tile containing biome classification, climate data, and physical properties.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MapTile(
    BiomeKind Biome,
    float Elevation,
    float Temperature,
    float Moisture,
    bool IsSolid,
    byte Variant,
    byte HeightLevel = 0)
{
    /// <summary>
    /// Gets the entity movement speed multiplier across this terrain tile.
    /// </summary>
    public float MoveSpeedMultiplier => BiomeProperties.Get(this.Biome).MoveSpeedMultiplier;

    /// <summary>Gets whether the tile is ground to put somebody on: not solid and not water.</summary>
    public bool IsDryGround => !this.IsSolid && !WaterWading.IsWater(this.Biome);

    /// <summary>Gets whether the tile is rock: solid, and neither water too deep to wade nor lava.</summary>
    public bool IsRock => this.IsSolid && !WaterWading.IsWater(this.Biome) && !this.IsLava;

    /// <summary>Gets whether the tile is lava (ADR-227 D8): solid ground of the underworld no higher than the floor, where rock
    /// stands above it and water has biomes of its own.</summary>
    public bool IsLava => this.IsSolid && this.HeightLevel == 0 && BiomeLand.IsUnderworld(this.Biome);
}
