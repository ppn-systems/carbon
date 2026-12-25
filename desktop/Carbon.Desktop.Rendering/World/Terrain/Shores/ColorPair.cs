// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>The colours at the two ends of an edge.</summary>
internal readonly record struct ColorPair(ColorRgba From, ColorRgba To)
{
    /// <summary>Gets the colour a share of the way along.</summary>
    public ColorRgba At(float t) => TerrainSurface.Lerp(this.From, this.To, t);

    /// <summary>Gets both ends with <paramref name="cover"/> of <paramref name="over"/> laid on them.</summary>
    public ColorPair Under(ColorRgba over, float cover) =>
        new(TerrainSurface.Lerp(this.From, over, cover), TerrainSurface.Lerp(this.To, over, cover));
}
