// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Topography;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The ledge sides seen from above, and the corners where a side runs on across the face it meets.</summary>
internal static class CliffSidePainter
{
    /// <summary>UI: width of a ledge side seen from above, before its inner edge is jagged.</summary>
    internal const float Width = 11f;

    private const float FaceHeight = TopographyRules.CliffFaceHeight;

    // Where a ledge turns, the side of the tile (lx, ly) runs on across the height of the face it meets: from the foot of
    // that face up, or down to it, `end` being the side of that span nearest the side's own tile.
    public static void Corner(CliffBaker.ISurroundings around, ChunkMeshBuilder builder, int lx, int ly, int wtx, int wty, float edge, float end, bool isEast, IVectorArtLibrary? art)
    {
        BiomeKind biome = around.TileAt(lx, ly).Biome;
        Side(builder, wtx, (wty * 32) - (int)FaceHeight, edge, end - FaceHeight, FaceHeight, isEast, CliffRock.For(biome, art));
    }

    // A ledge side seen from above: blocks of rock 8 to 18 units tall, their inner edge jagged. `edge` is the drop
    // itself and `from` the world row of its top: blocks lie on a world grid, so a strip drawn in pieces stays whole.
    // The west side faces the light, the east side is in shade.
    public static void Side(ChunkMeshBuilder builder, int line, int from, float edge, float y, float height, bool isEast, in CliffRock rock)
    {
        uint salt = isEast ? 5u : 7u;
        float shade = isEast ? 0.9f : 1.06f;
        for (int k = (from / CliffColumns.Pitch) - 2; CliffColumns.Start(k, line, salt) < from + height; k++)
        {
            float start = CliffColumns.Start(k, line, salt) - from;
            float end = CliffColumns.Start(k + 1, line, salt) - from;
            float top = y + MathF.Max(start, 0f);
            float bottom = y + MathF.Min(end, height);
            if (bottom <= top)
            {
                continue;
            }

            uint chip = CliffHash.Of(k, line, salt + 2u);
            float width = Width - (chip % 4u);
            float left = isEast ? edge - width : edge;
            ColorRgba body = CliffRock.Scale(rock.Base, shade * CliffColumns.Value(k, line, salt));

            // Corners are knocked off where a block ends, not where the strip is cut at a tile.
            float head = start >= 0f ? MathF.Min(2f, bottom - top) : 0f;
            float foot = end <= height ? MathF.Min(2f, bottom - top - head) : 0f;
            float inset = isEast ? left + 2f : left;
            builder.AddRectangle(new RectangleF(left, top + head, width, bottom - top - head - foot), body);
            if (head > 0f)
            {
                builder.AddRectangle(new RectangleF(inset, top, width - 2f, head), body);
                builder.AddRectangle(new RectangleF(left + 2f + ((chip >> 4) % 3u), top + 1f, 2f + ((chip >> 6) % 3u), MathF.Min(2f, bottom - top - 1f)), CliffRock.Scale(rock.Lit, shade));
                if (CliffColumns.HasSeam(k))
                {
                    builder.AddRectangle(new RectangleF(left, top - 1f, width, 1.5f), rock.Seam);
                }
            }

            if (foot > 0f)
            {
                builder.AddRectangle(new RectangleF(inset, bottom - foot, width - 2f, foot), CliffRock.Mix(body, rock.Seam, 0.45f));
            }

            // A broken ledge part way down the block.
            float at = y + start + 3f + ((chip >> 9) % 6u);
            if (at >= top && at + 2f < bottom)
            {
                builder.AddRectangle(new RectangleF(left + ((chip >> 12) % 5u), at, 3f + ((chip >> 15) % 4u), 1f), rock.Seam);
            }

            // Grass of the upper ground creeps over the inner edge here and there, along the side and never across it.
            float tuft = MathF.Min(4f + ((chip >> 20) % 4u), bottom - top - 2f);
            if (chip % 3u == 0u && start >= 0f && tuft > 0f)
            {
                builder.AddRectangle(new RectangleF(isEast ? left - 1f : left + width - 2f, top + 2f, 2f, tuft), rock.TuftLit);
            }
        }

        builder.AddRectangle(new RectangleF(isEast ? edge - 2f : edge, y, 2f, height), isEast ? rock.Seam : rock.Lit);
    }
}
