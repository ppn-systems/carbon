// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>What stands on a shore beyond its bands.</summary>
[Flags]
internal enum ShoreDecor
{
    None = 0,
    Turf = 1,
    Puddles = 2,
    Scum = 4,
    Reeds = 8,
    Ice = 16,
    Stones = 32,
    Basalt = 64,
}

/// <summary>
/// The look of one kind of shore, as data: bands outermost first, what stands on it and what foam breaks there.
/// </summary>
/// <param name="Land">Bands from the line into the land, outermost first.</param>
/// <param name="Water">Bands from the line into the water, outermost first.</param>
/// <param name="Decor">What stands on it.</param>
/// <param name="Foam">The foam.</param>
internal sealed record ShoreStyle(ShoreBand[] Land, ShoreBand[] Water, ShoreDecor Decor, ShoreFoam Foam);
