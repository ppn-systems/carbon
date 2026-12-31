// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores.Painters;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>
/// The look of one kind of shore, as data: bands outermost first, what stands on it and what foam breaks there.
/// </summary>
/// <param name="Land">Bands from the line into the land, outermost first.</param>
/// <param name="Water">Bands from the line into the water, outermost first.</param>
/// <param name="Decor">What stands on it.</param>
/// <param name="Foam">The foam.</param>
internal sealed record ShoreStyle(ShoreBand[] Land, ShoreBand[] Water, ShoreDecor Decor, ShoreFoam Foam);
