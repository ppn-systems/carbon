// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.BalanceSim;

/// <summary>An hour of gathering in one region of the underworld against one on the surface, for a hero of one level.</summary>
/// <param name="Region">The region.</param>
/// <param name="Level">Level of the hero, whom the monsters below fit.</param>
/// <param name="Below">Sale value of an hour at the veins of the region.</param>
/// <param name="Surface">Sale value of an hour at the two best ores the level works on the surface.</param>
internal sealed record BelowRow(BiomeKind Region, int Level, double Below, double Surface)
{
    /// <summary>Gets the hour below in hours on the surface.</summary>
    public double Ratio => this.Surface <= 0d ? 0d : this.Below / this.Surface;
}
