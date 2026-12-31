// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

/// <summary>One stone of a rock shore: along the edge, out from the line into the water, and its size, in art pixels.</summary>
internal readonly record struct ShoreStone(int Along, int Out, int Width, int Height);
