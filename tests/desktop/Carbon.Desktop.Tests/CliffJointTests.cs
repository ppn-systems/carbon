// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Cliffs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A ledge is drawn tile by tile, and no tile edge shows in its stones (prompt 285).</summary>
public sealed class CliffJointTests
{
    private const float Tile = 32f;

    [Fact]
    public void A_south_face_drawn_tile_by_tile_looks_like_one_face()
    {
        CliffRock rock = CliffRock.For(BiomeKind.LushPlains, art: null);
        ColorRgba ground = new(90, 140, 70, 255);
        ChunkMeshBuilder whole = new();
        ChunkMeshBuilder tiles = new();

        CliffFacePainter.Add(whole, new Vector2(0f, Tile), new Vector2(8 * Tile, Tile), 3, in rock, ground);
        for (int i = 0; i < 8; i++)
        {
            CliffFacePainter.Add(tiles, new Vector2(i * Tile, Tile), new Vector2((i + 1) * Tile, Tile), 3, in rock, ground);
        }

        // Only the stones are compared: the lip hangs above them and starts its runs anew in each tile.
        Picture(tiles, 0f, Tile + 6f, 8 * Tile, 16f).Should().Equal(Picture(whole, 0f, Tile + 6f, 8 * Tile, 16f));
    }

    [Fact]
    public void A_side_drawn_tile_by_tile_looks_like_one_side()
    {
        CliffRock rock = CliffRock.For(BiomeKind.LushPlains, art: null);
        ColorRgba ground = new(90, 140, 70, 255);
        ChunkMeshBuilder whole = new();
        ChunkMeshBuilder tiles = new();

        CliffSidePainter.Side(whole, 3, Tile, 0f, 8 * Tile, isEast: true, in rock, ground);
        for (int i = 0; i < 8; i++)
        {
            CliffSidePainter.Side(tiles, 3, Tile, i * Tile, Tile, isEast: true, in rock, ground);
        }

        Picture(tiles, Tile - 14f, 0f, 18f, 8 * Tile).Should().Equal(Picture(whole, Tile - 14f, 0f, 18f, 8 * Tile));
    }

    // The colour on top at the middle of every half unit cell; the meshes are made of rectangles.
    private static List<uint> Picture(ChunkMeshBuilder builder, float left, float top, float width, float height)
    {
        List<uint> picture = [];
        for (float y = top + 0.26f; y < top + height; y += 0.5f)
        {
            for (float x = left + 0.26f; x < left + width; x += 0.5f)
            {
                uint colour = 0;
                for (int i = 0; i + 2 < builder.Indices.Length; i += 3)
                {
                    if (Holds(builder, i, new Vector2(x, y)))
                    {
                        colour = builder.Vertices[(int)builder.Indices[i]].Color;
                    }
                }

                picture.Add(colour);
            }
        }

        return picture;
    }

    private static bool Holds(ChunkMeshBuilder builder, int first, Vector2 p)
    {
        Vector2 a = builder.Vertices[(int)builder.Indices[first]].Position;
        Vector2 b = builder.Vertices[(int)builder.Indices[first + 1]].Position;
        Vector2 c = builder.Vertices[(int)builder.Indices[first + 2]].Position;
        float ab = Cross(b - a, p - a);
        float bc = Cross(c - b, p - b);
        float ca = Cross(a - c, p - c);
        return (ab >= 0f && bc >= 0f && ca >= 0f) || (ab <= 0f && bc <= 0f && ca <= 0f);
    }

    private static float Cross(Vector2 u, Vector2 v) => (u.X * v.Y) - (u.Y * v.X);
}
