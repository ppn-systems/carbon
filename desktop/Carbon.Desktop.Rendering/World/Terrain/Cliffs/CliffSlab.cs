// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>A quad hanging below the edge a-b.</summary>
internal static class CliffSlab
{
    // A quad between the edge a-b (from fraction t0 to t1 of it), offset down by `top`, `height` tall.
    public static void Add(ChunkMeshBuilder builder, Vector2 a, Vector2 b, float t0, float t1, float top, float height, ColorRgba color)
    {
        Vector2 p0 = Vector2.Lerp(a, b, t0) + new Vector2(0f, top);
        Vector2 p1 = Vector2.Lerp(a, b, t1) + new Vector2(0f, top);
        Vector2 down = new(0f, height);
        builder.AddTriangle(p0, p1, p1 + down, color);
        builder.AddTriangle(p0, p1 + down, p0 + down, color);
    }
}
