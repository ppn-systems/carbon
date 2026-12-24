// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>
/// The patches a decal layer clusters in: its chance falls to nothing outside them and rises in their middle. Layers
/// naming the same field gather in the same places.
/// </summary>
public enum BiomeDecalField : byte
{
    /// <summary>Scattered evenly.</summary>
    None = 0,

    /// <summary>Grass tufts, flowers and the plants of the forest floor.</summary>
    Flora = 1,

    /// <summary>Fallen leaves, pebbles and other litter.</summary>
    Litter = 2,

    /// <summary>Long bands across the wind (snow drifts).</summary>
    Drift = 3,
}
