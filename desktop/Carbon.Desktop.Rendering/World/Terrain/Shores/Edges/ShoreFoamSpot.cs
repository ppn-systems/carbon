// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>
/// A stretch of coast the foam breaks on.
/// </summary>
/// <param name="Edge">The edge it lies on.</param>
/// <param name="Corners">How the edge ends, which shapes its line.</param>
/// <param name="Foam">The kind of foam; none for a spot that is no shore.</param>
/// <param name="Along">Where it starts, in art pixels along the edge.</param>
/// <param name="Length">How long it is.</param>
/// <param name="Out">How far out from the line it breaks: at a stone in the water, its foot.</param>
/// <param name="Rects">The most rectangles it draws in a frame.</param>
internal readonly record struct ShoreFoamSpot(
    GroundEdge Edge, ShoreCorners Corners, ShoreFoam Foam, int Along, int Length, int Out, int Rects);
