// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>A band hanging below the edge a-b.</summary>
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

    /// <summary>
    /// The same band in art pixels: level under a level edge, and stairs of <paramref name="step"/> (two pixels, or wider where stones hide the band) under a slanted one, so that no
    /// smooth line runs across the ground.
    /// </summary>
    public static void Stepped(
        ChunkMeshBuilder builder, Vector2 a, Vector2 b, float top, float height, ColorRgba color, float step = 2f * ArtPixels.Size)
    {
        if (a.Y == b.Y)
        {
            Add(builder, a, b, 0f, 1f, top, height, color);
            return;
        }

        for (float x = a.X; x < b.X; x += step)
        {
            float width = MathF.Min(step, b.X - x);
            float y = HeightAt(a, b, x + (width * 0.5f));
            builder.AddRectangle(new RectangleF(x, y + top, width, height), color);
        }
    }

    /// <summary>The height of the edge a-b at <paramref name="x"/>, on the art pixel grid where it is slanted.</summary>
    public static float HeightAt(Vector2 a, Vector2 b, float x)
    {
        if (a.Y == b.Y)
        {
            return a.Y;
        }

        float y = a.Y + ((b.Y - a.Y) * Math.Clamp((x - a.X) / (b.X - a.X), 0f, 1f));
        return MathF.Round(y / ArtPixels.Size) * ArtPixels.Size;
    }
}
