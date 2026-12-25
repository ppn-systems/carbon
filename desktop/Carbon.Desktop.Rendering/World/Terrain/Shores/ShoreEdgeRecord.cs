// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// One edge of a chunk's coast with what its tiles give it.
/// </summary>
/// <param name="Edge">Where it runs.</param>
/// <param name="Style">The look of the land it belongs to.</param>
/// <param name="Biome">The land biome.</param>
/// <param name="Corners">How it ends.</param>
/// <param name="LandX">The land tile, local to the chunk.</param>
/// <param name="LandY">The land tile, local to the chunk.</param>
/// <param name="Side">The side (0 to 3) of a straight edge, or 4 + the corner of a cut.</param>
/// <param name="Seed">A hash of the land tile and side in the world.</param>
/// <param name="Water">The water colour at its two ends.</param>
/// <param name="Land">The ground colour at its two ends.</param>
internal readonly record struct ShoreEdgeRecord(
    GroundEdge Edge, ShoreStyle Style, BiomeKind Biome, ShoreCorners Corners, int LandX, int LandY, int Side, uint Seed, ColorPair Water, ColorPair Land)
{
    /// <summary>Gets whether the edge is the hypotenuse of a cut corner.</summary>
    public bool IsCut => this.Side >= TileSides.Count;

    /// <summary>Gets whether the tile (<paramref name="lx"/>, <paramref name="ly"/>) is the water across the edge.</summary>
    public bool IsAcross(int lx, int ly)
    {
        if (this.IsCut)
        {
            return false;
        }

        (int dx, int dy) = TileSides.Offset(this.Side);
        return lx == this.LandX + dx && ly == this.LandY + dy;
    }
}

/// <summary>The colours at the two ends of an edge.</summary>
internal readonly record struct ColorPair(ColorRgba From, ColorRgba To)
{
    /// <summary>Gets the colour a share of the way along.</summary>
    public ColorRgba At(float t) => TerrainSurface.Lerp(this.From, this.To, t);

    /// <summary>Gets both ends with <paramref name="cover"/> of <paramref name="over"/> laid on them.</summary>
    public ColorPair Under(ColorRgba over, float cover) =>
        new(TerrainSurface.Lerp(this.From, over, cover), TerrainSurface.Lerp(this.To, over, cover));
}
