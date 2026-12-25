// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// One strip to paint beside an edge.
/// </summary>
/// <param name="Kind">What it covers.</param>
/// <param name="Sign">For a band: +1 towards the land, -1 towards the water.</param>
/// <param name="Least">For a band: its shortest reach.</param>
/// <param name="Most">For a band: its longest.</param>
/// <param name="Salt">The wave its reach swings on.</param>
/// <param name="Beyond">Art pixels added to the reach.</param>
/// <param name="Caps">Whether it goes on past the ends of the edge, round the corner.</param>
/// <param name="Color">The colours at the two ends of the edge.</param>
/// <param name="Mark">The mark of its vertices.</param>
internal readonly record struct Strip(
    StripKind Kind, int Sign, int Least, int Most, uint Salt, int Beyond, bool Caps, ColorPair Color, float Mark)
{
    /// <summary>
    /// Gets whether the band is measured from the tile edge instead of the line: a wide soft one on its own side of the
    /// coast, whose near end a flood or a spit covers. It costs far fewer rectangles.
    /// </summary>
    public bool FromEdge { get; init; }
}
