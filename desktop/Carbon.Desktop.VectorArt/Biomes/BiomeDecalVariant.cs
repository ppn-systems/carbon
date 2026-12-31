// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Biomes;

/// <summary>One decal drawing with its bounds in 32x32 tile space (used to jitter it without leaving the tile).</summary>
/// <param name="Shapes">The shapes.</param>
/// <param name="Min">Top-left of the bounds.</param>
/// <param name="Max">Bottom-right of the bounds.</param>
public readonly record struct BiomeDecalVariant(CompiledVectorShape[] Shapes, Vector2 Min, Vector2 Max);
