// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Topography;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The ledge sides seen from above, and the stones where a side meets a face.</summary>
internal static class CliffSidePainter
{
    private const float P = ArtPixels.Size;
    private const float FaceHeight = TopographyRules.CliffFaceHeight;

    /// <summary>The width of the narrowest stone of a side, 6 art pixels.</summary>
    internal const float Width = 6f * P;

    private static readonly ColorRgba s_near = SunShadow.Shade(90);
    private static readonly ColorRgba s_far = SunShadow.Shade(40);

    // Where a ledge turns, the side of the tile (lx, ly) runs on across the height of the face it meets: one corner stone,
    // `end` being the side of that span nearest the side's own tile.
    public static void Corner(CliffBaker.ISurroundings around, ChunkMeshBuilder builder, int lx, int ly, float edge, float end, bool isEast, IVectorArtLibrary? art)
    {
        BiomeKind biome = around.TileAt(lx, ly).Biome;
        CornerStone(builder, edge, end - FaceHeight, FaceHeight, isEast, CliffRock.For(biome, art));
    }

    /// <summary>The corner stone over the meeting of a side and a face: its outer side is <paramref name="edge"/>.</summary>
    public static void CornerStone(ChunkMeshBuilder builder, float edge, float top, float height, bool isEast, in CliffRock rock)
    {
        const float W = Width + P;
        float left = isEast ? edge - W : edge;
        builder.AddRectangle(new RectangleF(left - (isEast ? 0f : P), top - P, W + P, height + (2f * P)), rock.Seam);
        CliffBlock.Add(builder, new RectangleF(left, top - P, W - (isEast ? 0f : P), height + P), in rock, isEast ? 1.02f : 1.16f);
    }

    // A ledge side seen from above: stepped stones 6 to 8 art pixels wide, 3 to 7 long. `edge` is the drop itself; the
    // stones lie on a world grid, so a strip drawn in pieces stays whole. The west side faces the light, the east side is
    // in shade, and the shade it casts lies on the lower ground only.
    public static void Side(ChunkMeshBuilder builder, int line, float edge, float y, float height, bool isEast, in CliffRock rock, ColorRgba ground)
    {
        uint salt = isEast ? 5u : 7u;
        float toward = isEast ? 1f : -1f;
        float outer = isEast ? edge : edge - (2f * P);
        builder.AddRectangle(new RectangleF(outer, y, 2f * P, height), s_near);
        builder.AddRectangle(new RectangleF(isEast ? edge + (2f * P) : edge - (3f * P), y, P, height), s_far);
        builder.AddRectangle(new RectangleF(isEast ? edge - Width : edge, y, Width, height), ColorRgba.MixKeepingAlpha(rock.Base, rock.Seam, 0.55f));

        for (int k = CliffCourse.First(y); CliffCourse.Start(k, line, salt) < y + height; k++)
        {
            float from = CliffCourse.Start(k, line, salt);
            float to = CliffCourse.Start(k + 1, line, salt) - P;
            float top = MathF.Max(from, y);
            float bottom = MathF.Min(to, y + height);
            float lipBottom = MathF.Min(to + P, y + height);
            if (lipBottom <= top)
            {
                continue;
            }

            uint hash = CliffHash.Of(k, line, salt + 2u);
            float width = Width + (hash % 3u * P);
            float left = isEast ? edge - width : edge;
            float value = (isEast ? 1f : 1.14f) + ((hash >> 4) % 3u * 0.05f);
            CliffBlock.Add(builder, new RectangleF(left, from, width, to - from), new RectangleF(left, top, width, bottom - top), in rock, value);
            CliffLipPainter.Side(builder, isEast ? left : left + width, top, lipBottom - top, toward, hash >> 8, ground);
        }
    }
}
