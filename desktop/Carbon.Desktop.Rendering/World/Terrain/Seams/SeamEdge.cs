// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

using Carbon.Desktop.Rendering.World.Terrain.Shores;

namespace Carbon.Desktop.Rendering.World.Terrain.Seams;

/// <summary>
/// One side shared by two grounds. The edge runs into the weaker one.
/// </summary>
/// <param name="Edge">Where it runs.</param>
/// <param name="Strong">The biome on top.</param>
/// <param name="Weak">The biome that gives way.</param>
/// <param name="StrongColor">The ground of the upper one at the two ends.</param>
/// <param name="WeakColor">The ground of the lower one at the two ends.</param>
/// <param name="Along">The world tile along the edge's axis, which the clusters are spaced by.</param>
/// <param name="Seed">A hash of the side in the world.</param>
/// <param name="Height">The height both grounds lie at.</param>
/// <param name="Cluster">Whether loose patches lie by it.</param>
internal readonly record struct SeamEdge(
    GroundEdge Edge, BiomeKind Strong, BiomeKind Weak, ColorPair StrongColor, ColorPair WeakColor, int Along, uint Seed,
    byte Height = 0, bool Cluster = false);
