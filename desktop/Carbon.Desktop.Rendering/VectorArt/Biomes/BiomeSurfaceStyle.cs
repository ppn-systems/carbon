// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Biomes;

/// <summary>
/// Compiled ground colour field of a biome. Colours are 0..255 vectors so they can be blended before they are
/// quantised into vertex colours.
/// </summary>
/// <param name="Pattern">The field pattern.</param>
/// <param name="Colors">Colour stops (at least one).</param>
/// <param name="Accent">Accent colour used by the peat and rock patterns.</param>
/// <param name="Scale">Spatial scale multiplier (larger = bigger features).</param>
/// <param name="Variation">Mid-frequency brightness variation (fraction).</param>
/// <param name="Grain">Per-vertex brightness jitter (fraction).</param>
public sealed record BiomeSurfaceStyle(
    BiomeSurfacePattern Pattern,
    Vector3[] Colors,
    Vector3 Accent,
    float Scale,
    float Variation,
    float Grain)
{
    /// <summary>Creates a flat style from a single ground colour (blueprints without a <c>surface</c> block).</summary>
    /// <param name="ground">Ground colour as a 0..255 vector.</param>
    /// <returns>A patches style with two close stops around <paramref name="ground"/>.</returns>
    public static BiomeSurfaceStyle FromGround(Vector3 ground) =>
        new(BiomeSurfacePattern.Patches, [ground * 0.94f, ground * 1.04f], ground * 0.8f, 1f, 0.04f, 0.04f);
}
