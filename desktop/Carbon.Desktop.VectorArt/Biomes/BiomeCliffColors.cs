// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>The colours of a biome's cliff walls.</summary>
/// <param name="Base">The primary face colour.</param>
/// <param name="Strata">The colour of the horizontal strata stripes.</param>
/// <param name="Shadow">The colour of the drop shadow at the base.</param>
public readonly record struct BiomeCliffColors(ColorRgba Base, ColorRgba Strata, ColorRgba Shadow);
