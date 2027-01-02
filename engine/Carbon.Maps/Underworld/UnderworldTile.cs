// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>One tile of the underworld's ground.</summary>
/// <param name="Region">The land it is of.</param>
/// <param name="Soil">What it is.</param>
/// <param name="HeightLevel">How high it stands: 0 the floor, 1 a terrace, 2 rock.</param>
internal readonly record struct UnderworldTile(UnderworldRegion Region, UnderworldSoil Soil, byte HeightLevel)
{
    public bool IsSolid => this.Soil is UnderworldSoil.Rock or UnderworldSoil.Lava or UnderworldSoil.DeepWater;
}
