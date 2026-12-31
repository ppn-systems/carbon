// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// One band of a shore, from the waterline to its reach: on the land side or the water side.
/// </summary>
/// <param name="Least">The shortest reach from the line, in art pixels.</param>
/// <param name="Most">The longest; equal to <paramref name="Least"/> for a band of one width.</param>
/// <param name="Salt">Which wave the reach swings on; bands with one salt swing together.</param>
/// <param name="Color">Its colour.</param>
/// <param name="Cover">How much of the colour lies over the water under it, 1 for a solid band.</param>
/// <param name="Facing">Which edges show it.</param>
/// <param name="Beyond">Art pixels added to the reach.</param>
internal readonly record struct ShoreBand(
    int Least, int Most, uint Salt, ColorRgba Color, float Cover = 1f, ShoreFacing Facing = ShoreFacing.Any, int Beyond = 0);
