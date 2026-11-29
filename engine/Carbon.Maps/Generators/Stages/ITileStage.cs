// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// One step of per-tile terrain synthesis (elevation, climate, hydrology, biome...). Stages run in a
/// fixed order and must be pure functions of the seed and the coordinate, so generation stays deterministic.
/// </summary>
public interface ITileStage
{
    /// <summary>Advances the sample.</summary>
    /// <param name="sample">The tile being synthesised.</param>
    /// <returns><c>false</c> when the stage finalised <see cref="TileSample.Tile"/> and later stages must be skipped.</returns>
    bool Apply(ref TileSample sample);
}
