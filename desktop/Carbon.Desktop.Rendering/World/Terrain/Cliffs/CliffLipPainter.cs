// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>
/// The lip the higher ground ends in: its own colour one value lighter, 2 art pixels wide, hanging over the drop in runs of
/// 3 to 7 pixels.
/// </summary>
internal static class CliffLipPainter
{
    private const float P = ArtPixels.Size;
    private const float Lift = 1.14f;
    private const float Under = 0.78f;

    /// <summary>The lip along the edge a-b of a south drop, which may be slanted, hanging downward.</summary>
    public static void South(ChunkMeshBuilder builder, Vector2 a, Vector2 b, int line, ColorRgba ground)
    {
        ColorRgba lip = CliffRock.Scale(ground, Lift);
        CliffSlab.Stepped(builder, a, b, -P, 2f * P, lip);
        for (int k = CliffCourse.First(a.X); CliffCourse.Start(k, line, 13u) < b.X; k++)
        {
            uint hash = CliffHash.Of(k, line, 14u);
            float start = MathF.Max(CliffCourse.Start(k, line, 13u), a.X);
            float end = MathF.Min(CliffCourse.Start(k + 1, line, 13u), b.X);
            float hang = (hash % 4u == 3u ? 1u : hash % 4u) * P;
            if (end <= start || hang <= 0f)
            {
                continue;
            }

            float y = CliffSlab.HeightAt(a, b, (start + end) * 0.5f);
            builder.AddRectangle(new RectangleF(start, y + P, end - start, hang), lip);
            builder.AddRectangle(new RectangleF(start, y + P + hang, end - start, P), CliffRock.Scale(ground, Under));
        }
    }

    /// <summary>The lip along the straight north edge of a tile, seen from above.</summary>
    public static void North(ChunkMeshBuilder builder, float x, float y, float width, int line, ColorRgba ground)
    {
        ColorRgba lip = CliffRock.Scale(ground, Lift);
        builder.AddRectangle(new RectangleF(x, y, width, P), lip);
        for (int k = CliffCourse.First(x); CliffCourse.Start(k, line, 15u) < x + width; k++)
        {
            float start = MathF.Max(CliffCourse.Start(k, line, 15u), x);
            float end = MathF.Min(CliffCourse.Start(k + 1, line, 15u), x + width);
            if (end > start && CliffHash.Of(k, line, 16u) % 3u != 0u)
            {
                builder.AddRectangle(new RectangleF(start, y + P, end - start, P), lip);
            }
        }
    }

    /// <summary>
    /// The piece of lip over one stone of a ledge side: <paramref name="inner"/> is where the stone meets the higher ground,
    /// <paramref name="toward"/> the direction of the drop (-1 west, +1 east).
    /// </summary>
    public static void Side(ChunkMeshBuilder builder, float inner, float top, float height, float toward, uint hash, ColorRgba ground)
    {
        float hang = 1f + (hash % 2u);
        float left = toward > 0f ? inner - P : inner - (hang * P);
        builder.AddRectangle(new RectangleF(left, top, (hang + 1f) * P, height), CliffRock.Scale(ground, Lift));
    }
}
