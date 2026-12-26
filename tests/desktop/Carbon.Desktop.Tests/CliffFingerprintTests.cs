// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Cliffs and waterfalls look exactly as they did before their classes were taken apart (prompt 263): every vertex and
/// index of their meshes is folded into one number per scene. Prompt 285 redrew the ledges (a lip, broken stones, stepped
/// sides and a corner stone) and recorded the two rock scenes anew; the waterfall kept its picture.
/// </summary>
public sealed class CliffFingerprintTests
{
    private const float Tile = 32f;
    private const int Side = 6;

    // Rows north to south; a digit is the height, a letter the same height of water (a = 0, b = 1, c = 2).
    private static readonly Dictionary<string, string[]> s_scenes = new()
    {
        ["plateau"] = ["000000", "011110", "012210", "012210", "011110", "000000"],
        ["chamfer"] = ["000000", "011000", "011100", "011110", "010000", "000000"],
        ["waterfall"] = ["000000", "0bbb00", "0bbbb0", "0aaaa0", "aaaaaa", "000000"],
    };

    [Theory]
    [InlineData("plateau", "2408:0:99E3158D05898F05")]
    [InlineData("chamfer", "1532:0:45D730AC9B161A8D")]
    [InlineData("waterfall", "415:4:AB96443C57F61B4C")]
    public void Bake_CliffScene_MatchesItsFingerprint(string scene, string fingerprint) =>
        Fingerprint(s_scenes[scene]).Should().Be(fingerprint);

    private static string Fingerprint(string[] rows)
    {
        Scene around = new(rows);
        ChunkMeshBuilder builder = new();
        List<ChunkTerrainRenderer.WaterfallEdge> waterfalls = [];
        CliffBaker baker = new(around, waterfalls);
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                ref readonly MapTile tile = ref around.TileAt(x, y);
                baker.BakeFoot(builder, x, y, x - 3, y + 7, x * Tile, y * Tile, in tile, Tile, art: null);
                baker.BakeFaces(builder, x, y, x - 3, y + 7, x * Tile, y * Tile, in tile, Tile, art: null);
                baker.BakeSplash(builder, x, y, x - 3, y + 7, x * Tile, y * Tile, in tile, Tile);
            }
        }

        ulong hash = 14695981039346656037UL;
        foreach (GroundVertex vertex in builder.Vertices)
        {
            Fold(ref hash, BitConverter.SingleToUInt32Bits(vertex.Position.X));
            Fold(ref hash, BitConverter.SingleToUInt32Bits(vertex.Position.Y));
            Fold(ref hash, vertex.Color);
            Fold(ref hash, BitConverter.SingleToUInt32Bits(vertex.Mark));
        }

        foreach (uint index in builder.Indices)
        {
            Fold(ref hash, index);
        }

        foreach (ChunkTerrainRenderer.WaterfallEdge edge in waterfalls)
        {
            Fold(ref hash, BitConverter.SingleToUInt32Bits(edge.A.X + (edge.B.Y * 1024f)));
            Fold(ref hash, unchecked((uint)edge.Seed));
        }

        return string.Create(CultureInfo.InvariantCulture, $"{builder.VertexCount}:{waterfalls.Count}:{hash:X16}");
    }

    private static void Fold(ref ulong hash, uint value) => hash = unchecked((hash ^ value) * 1099511628211UL);

    private sealed class Scene : CliffBaker.ISurroundings
    {
        private readonly MapTile[] _tiles = new MapTile[Side * Side];
        private readonly MapTile _outside = new() { Biome = BiomeKind.LushPlains };

        public Scene(string[] rows)
        {
            for (int y = 0; y < Side; y++)
            {
                for (int x = 0; x < Side; x++)
                {
                    char c = rows[y][x];
                    bool water = char.IsLetter(c);
                    _tiles[(y * Side) + x] = new MapTile
                    {
                        Biome = water ? BiomeKind.ShallowWater : BiomeKind.LushPlains,
                        HeightLevel = (byte)(water ? c - 'a' : c - '0'),
                    };
                }
            }
        }

        public ref readonly MapTile TileAt(int lx, int ly)
        {
            if (lx is >= 0 and < Side && ly is >= 0 and < Side)
            {
                return ref _tiles[(ly * Side) + lx];
            }

            return ref _outside;
        }

        public ColorRgba CornerColorAt(int cx, int cy, in MapTile tile, IVectorArtLibrary? art) =>
            new((byte)(80 + cx), (byte)(130 + cy), 70, 255);
    }
}
