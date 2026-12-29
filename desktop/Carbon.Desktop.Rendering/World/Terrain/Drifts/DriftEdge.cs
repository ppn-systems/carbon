// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Drifts;

/// <summary>
/// One side of a paved tile that open ground lies beyond, seen in cells of the art pixel: how far along the side, and how
/// deep from it into the paving (below zero is out on the ground).
/// </summary>
/// <param name="Origin">The west or north end of the side.</param>
/// <param name="Along">One step along the side, east or south.</param>
/// <param name="Inward">One step from the side into the paving.</param>
internal readonly record struct DriftEdge(Vector2 Origin, Vector2 Along, Vector2 Inward)
{
    /// <summary>
    /// Gets whether what lies on this side turns its lip down or right, away from the light: the north and the west side.
    /// The south and the east side turn it toward the light.
    /// </summary>
    public bool LipInShade => this.Inward.X + this.Inward.Y > 0f;

    /// <summary>Fills the cells from <paramref name="from"/> to <paramref name="to"/> along and <paramref name="near"/> to <paramref name="far"/> deep.</summary>
    public void Fill(ChunkMeshBuilder builder, int from, int to, int near, int far, ColorRgba color)
    {
        Vector2 a = this.Origin + (this.Along * (from * ArtPixels.Size)) + (this.Inward * (near * ArtPixels.Size));
        Vector2 b = this.Origin + (this.Along * (to * ArtPixels.Size)) + (this.Inward * (far * ArtPixels.Size));
        Vector2 min = Vector2.Min(a, b);
        builder.AddRectangle(new RectangleF(min.X, min.Y, MathF.Abs(b.X - a.X), MathF.Abs(b.Y - a.Y)), color);
    }
}
