// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Ledges have no uncovered span, whatever the shape of the upper ground (prompt 142).</summary>
public sealed class CliffBakerTests
{
    private const float Tile = 32f;
    private const int Inner = 3;

    // Every shape of a 3x3 plateau in lower ground: every pair of neighbouring cliff masks occurs in one of them.
    [Fact]
    public void BakeFaces_EveryPlateauShape_LeavesNoUncoveredSpan()
    {
        for (int shape = 1; shape < 1 << (Inner * Inner); shape++)
        {
            Plateau plateau = new(shape);
            List<(Vector2, Vector2, Vector2)> triangles = Bake(plateau);
            foreach ((Vector2 point, string what) in plateau.LedgePoints())
            {
                Covered(triangles, point).Should().BeTrue($"shape {shape}: {what} at {point} must be drawn");
            }
        }
    }

    // A one-tile rim under higher ground has a straight foot though both its ends are open.
    [Fact]
    public void BakeFoot_UnderAThinRim_LaysShadeAndStones()
    {
        Plateau rim = new(0b000_010_000); // one upper tile with nothing north of it
        ChunkMeshBuilder builder = new();

        new CliffBaker(rim, []).BakeFoot(builder, 1, 2, 1, 2, Tile, 2 * Tile, in rim.TileAt(1, 2), Tile, art: null);

        builder.Vertices.Length.Should().BeGreaterThan(8, "two shade bands and at least two stones");
    }

    private static List<(Vector2, Vector2, Vector2)> Bake(Plateau plateau)
    {
        ChunkMeshBuilder builder = new();
        CliffBaker baker = new(plateau, []);
        for (int y = -1; y <= Inner; y++)
        {
            for (int x = -1; x <= Inner; x++)
            {
                baker.BakeFaces(builder, x, y, x, y, x * Tile, y * Tile, in plateau.TileAt(x, y), Tile, art: null);
            }
        }

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        List<uint> indices = (List<uint>)typeof(ChunkMeshBuilder).GetField("_indices", Private)!.GetValue(builder)!;
        ReadOnlySpan<VertexColor> vertices = builder.Vertices;
        List<(Vector2, Vector2, Vector2)> triangles = new(indices.Count / 3);
        for (int i = 0; i + 2 < indices.Count; i += 3)
        {
            triangles.Add((
                Flat(vertices[(int)indices[i]].Position),
                Flat(vertices[(int)indices[i + 1]].Position),
                Flat(vertices[(int)indices[i + 2]].Position)));
        }

        return triangles;

        static Vector2 Flat(Vector3 v) => new(v.X, v.Y);
    }

    private static bool Covered(List<(Vector2 A, Vector2 B, Vector2 C)> triangles, Vector2 p)
    {
        foreach ((Vector2 a, Vector2 b, Vector2 c) in triangles)
        {
            float d1 = Cross(b - a, p - a);
            float d2 = Cross(c - b, p - b);
            float d3 = Cross(a - c, p - c);
            if (!((d1 < -0.001f || d2 < -0.001f || d3 < -0.001f) && (d1 > 0.001f || d2 > 0.001f || d3 > 0.001f)))
            {
                return true;
            }
        }

        return false;

        static float Cross(Vector2 u, Vector2 v) => (u.X * v.Y) - (u.Y * v.X);
    }

    private sealed class Plateau : CliffBaker.ISurroundings
    {
        private readonly int _shape;
        private readonly MapTile[] _tiles = new MapTile[2];

        public Plateau(int shape)
        {
            _shape = shape;
            _tiles[0] = new MapTile { Biome = BiomeKind.LushPlains, HeightLevel = 0 };
            _tiles[1] = new MapTile { Biome = BiomeKind.LushPlains, HeightLevel = 1 };
        }

        public ref readonly MapTile TileAt(int lx, int ly) => ref _tiles[this.Upper(lx, ly) ? 1 : 0];

        public ColorRgba CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) => new(90, 140, 70, 255);

        // Points that the drop must paint: along each south face or slope, down each side, and in each open corner.
        public IEnumerable<(Vector2 Point, string What)> LedgePoints()
        {
            for (int y = 0; y < Inner; y++)
            {
                for (int x = 0; x < Inner; x++)
                {
                    if (!this.Upper(x, y))
                    {
                        continue;
                    }

                    bool south = !this.Upper(x, y + 1);
                    bool east = !this.Upper(x + 1, y);
                    bool west = !this.Upper(x - 1, y);
                    Vector2 origin = new(x * Tile, y * Tile);
                    if (south && (east ^ west) && this.Upper(x, y - 1))
                    {
                        for (float at = 0.5f; at < Tile; at += 1f)
                        {
                            float top = east ? Tile - 14f - at : at - 14f;
                            yield return (origin + new Vector2(at, top + 7f), $"the slope of ({x},{y})");
                        }

                        continue;
                    }

                    for (float at = 0.5f; at < Tile; at += 1f)
                    {
                        if (south)
                        {
                            yield return (origin + new Vector2(at, Tile - 7f), $"the south face of ({x},{y})");
                        }

                        float side = south ? Tile - 14f : Tile;
                        if (east && at < side)
                        {
                            yield return (origin + new Vector2(Tile - 4f, at), $"the east side of ({x},{y})");
                        }

                        if (west && at < side)
                        {
                            yield return (origin + new Vector2(4f, at), $"the west side of ({x},{y})");
                        }
                    }

                    // A face whose ledge turns down one tile further west or east closes that corner.
                    if (south && !west && this.Upper(x - 1, y + 1) && this.Upper(x - 1, y) && this.IsSide(x - 1, y + 1, 1))
                    {
                        yield return (origin + new Vector2(-5f, Tile - 7f), $"the corner west of ({x},{y})");
                    }

                    if (south && !east && this.Upper(x + 1, y + 1) && this.IsSide(x + 1, y + 1, -1))
                    {
                        yield return (origin + new Vector2(Tile + 5f, Tile - 7f), $"the corner east of ({x},{y})");
                    }
                }
            }
        }

        private bool IsSide(int x, int y, int across)
        {
            bool open = !this.Upper(x + across, y);
            bool slope = !this.Upper(x, y + 1) && this.Upper(x - across, y) && this.Upper(x, y - 1);
            return open && !slope;
        }

        private bool Upper(int x, int y) => x is >= 0 and < Inner && y is >= 0 and < Inner && (_shape & (1 << ((y * Inner) + x))) != 0;
    }
}
