// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Graphics.Batching.ArtPixels;

/// <summary>What is drawn while this lives goes onto the art-pixel grid; see <see cref="GeometryBatch.ArtPixels"/>.</summary>
public readonly ref struct ArtPixelScope
{
    private readonly GeometryBatch? _batch;

    internal ArtPixelScope(GeometryBatch batch) => _batch = batch;

    /// <summary>Goes back to the sharp drawing.</summary>
    public void Dispose() => _batch?.EndArtPixels();
}
