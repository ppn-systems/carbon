// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Topography;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>
/// The one slanted face of a chamfered corner: the lower ground in the cut away triangle, the foot shade, the face or
/// curtain along the slope and the fallen stones.
/// </summary>
internal static class CliffSlopePainter
{
    private const float FaceHeight = TopographyRules.CliffFaceHeight;

    public static void Paint(
        CliffBaker.ISurroundings around, ChunkMeshBuilder builder, List<WaterfallEdge> waterfalls, int lx, int ly, int wtx,
        int wty, float x, float y, byte height, bool east, float s, in CliffRock rock, ColorRgba ground, bool isWater,
        IVectorArtLibrary? art)
    {
        ref readonly MapTile below = ref around.TileAt(lx, ly + 1);
        ColorRgba nw = around.CornerColorAt(lx, ly, in below, art);
        ColorRgba ne = around.CornerColorAt(lx + 1, ly, in below, art);
        ColorRgba se = around.CornerColorAt(lx + 1, ly + 1, in below, art);
        ColorRgba sw = around.CornerColorAt(lx, ly + 1, in below, art);
        Vector2 a = east ? new(x, y + s - FaceHeight) : new(x, y - FaceHeight);
        Vector2 b = east ? new(x + s, y - FaceHeight) : new(x + s, y + s - FaceHeight);
        if (east)
        {
            builder.AddTriangle(new Vector2(x + s, y), new Vector2(x + s, y + s), new Vector2(x, y + s), ne, se, sw, TerrainShader.Ground);
        }
        else
        {
            builder.AddTriangle(new Vector2(x, y), new Vector2(x + s, y + s), new Vector2(x, y + s), nw, se, sw, TerrainShader.Ground);
        }

        if (!isWater)
        {
            CliffSlab.Add(builder, a, b, 0f, 1f, FaceHeight, CliffFootPainter.ShadeNear, CliffFootPainter.Near);
            CliffSlab.Add(builder, a, b, 0f, 1f, FaceHeight + CliffFootPainter.ShadeNear, CliffFootPainter.ShadeFar, CliffFootPainter.Far);
        }

        AddFace(builder, waterfalls, a, b, isWater, wtx, wty, in rock, ground);

        // Fallen stones along the foot of the slope, inside the cut-away triangle.
        if (!isWater)
        {
            for (int i = 0; i < 2; i++)
            {
                uint sh = CliffHash.Of(wtx, wty, 20u + (uint)i);
                float t = 0.3f + (0.35f * i) + (sh % 4u / 32f);
                Vector2 foot = Vector2.Lerp(a, b, t) + new Vector2(0f, FaceHeight + 1f);
                CliffStonePainter.Fallen(builder, foot.X - 2f, MathF.Min(foot.Y, y + s - 4f), in rock);
            }
        }

        // The side of the tile above runs into the top of this slope: a block of rock carries it round.
        int across = east ? 1 : -1;
        if (!isWater && around.TileAt(lx + across, ly - 1).HeightLevel < height)
        {
            CliffSidePainter.Corner(around, builder, lx, ly - 1, wtx, wty, east ? x + s : x, y, isEast: east, art);
        }
    }

    /// <summary>A rock face, or the curtain of a waterfall, hanging under the edge a-b.</summary>
    public static void AddFace(
        ChunkMeshBuilder builder, List<WaterfallEdge> waterfalls, Vector2 a, Vector2 b, bool isWater, int wtx, int wty,
        in CliffRock rock, ColorRgba ground)
    {
        if (isWater)
        {
            WaterfallPainter.Curtain(builder, waterfalls, a, b, wtx, wty);
            return;
        }

        CliffFacePainter.Add(builder, a, b, wtx, wty, in rock, ground);
    }
}
