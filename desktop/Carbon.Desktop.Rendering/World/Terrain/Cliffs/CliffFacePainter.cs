// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Topography;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>A face of broken stones hanging under the edge a-b, which may be slanted.</summary>
internal static class CliffFacePainter
{
    /// <summary>The courses of stones: the upper one, and the one that meets the lower ground.</summary>
    internal const uint TopSalt = 1u;
    internal const uint FootSalt = 2u;

    private const float P = ArtPixels.Size;

    public static void Add(ChunkMeshBuilder builder, Vector2 a, Vector2 b, int wty, in CliffRock rock, ColorRgba ground)
    {
        const float H = TopographyRules.CliffFaceHeight;

        // The shade between the stones.
        CliffSlab.Stepped(builder, a, b, P, H - (2f * P), ColorRgba.MixKeepingAlpha(rock.Base, rock.Seam, 0.55f), 4f * P);
        Course(builder, a, b, wty, TopSalt, in rock);
        Course(builder, a, b, wty, FootSalt, in rock);
        CliffLipPainter.South(builder, a, b, wty, ground);
    }

    // One of the two courses of the face: broad stones, their joints apart from those of the other course.
    private static void Course(ChunkMeshBuilder builder, Vector2 a, Vector2 b, int line, uint salt, in CliffRock rock)
    {
        for (int k = CliffCourse.First(a.X); CliffCourse.Start(k, line, salt) < b.X; k++)
        {
            float from = CliffCourse.Start(k, line, salt);
            float to = CliffCourse.Start(k + 1, line, salt) - P;
            float start = MathF.Max(from, a.X);
            float end = MathF.Min(to, b.X);
            if (end <= start)
            {
                continue;
            }

            CliffFaceStone stone = CliffFaceStone.Of(k, line);
            float waist = WaistOf(k, line);
            float top = salt == TopSalt ? stone.Top : waist;
            float bottom = salt == TopSalt ? waist - P : TopographyRules.CliffFaceHeight + stone.Bottom;
            float lift = CliffSlab.HeightAt(a, b, (start + end) * 0.5f);
            float value = 1.06f + (CliffHash.Of(k, line, salt + 3u) % 3u * 0.06f) - (salt == TopSalt ? 0f : 0.09f);
            CliffBlock.Add(
                builder, new RectangleF(from, lift + top, to - from, bottom - top), new RectangleF(start, lift + top, end - start, bottom - top), in rock, value);
        }
    }

    // Where the two courses meet under stone k: a little above or below the middle of the face.
    private static float WaistOf(int k, int line) => (4f + (CliffHash.Of(k, line, 9u) % 3u)) * P;
}
