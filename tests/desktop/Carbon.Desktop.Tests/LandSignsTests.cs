// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the small signs of the land stand (prompt 284 D3).</summary>
public sealed class LandSignsTests
{
    private const int Size = Chunk2D.Size;

    [Fact]
    public void Compose_ForestWithABuildingARoadAndAShore_SetsSignsOnlyOnOpenLand()
    {
        int drawn = 0;
        for (int chunkX = 0; chunkX < 12; chunkX++)
        {
            byte[] biomes = new byte[Size * Size];
            byte[] ground = Ground(biomes);
            byte[] picture = new byte[ChunkPicture.PixelByteCount];

            ChunkPicture.Compose(new ChunkGround(ground, biomes, chunkX, 0, ExploredNeighbours.All), picture);

            foreach ((int x, int y) in Changed(ground, picture))
            {
                x.Should().BeInRange(1, Size - 2, "a sign keeps one tile from the chunk's edge");
                y.Should().BeInRange(1, Size - 2);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        Color(ground, x + dx, y + dy).Should().NotBe(MinimapPalette.Roof, $"tile ({x},{y}) is beside no building");
                        Color(ground, x + dx, y + dy).Should().NotBe(MinimapPalette.Paving, $"tile ({x},{y}) is beside no road");
                        biomes[((y + dy) * Size) + x + dx].Should().Be(biomes[(y * Size) + x], $"tile ({x},{y}) is beside no shore");
                    }
                }

                drawn++;
            }
        }

        drawn.Should().BeGreaterThan(200, "the forest does carry signs");
    }

    [Fact]
    public void Compose_UnderTheFog_SetsNoSignOnTheEdge()
    {
        for (int chunkX = 0; chunkX < 12; chunkX++)
        {
            byte[] biomes = new byte[Size * Size];
            Array.Fill(biomes, (byte)BiomeKind.AncientForest);
            byte[] ground = Ground(biomes, plain: true);
            byte[] bare = (byte[])ground.Clone();
            byte[] beach = new byte[Size * Size];
            Array.Fill(beach, (byte)BiomeKind.BeachSand);
            byte[] fogOnly = new byte[ChunkPicture.PixelByteCount];
            byte[] picture = new byte[ChunkPicture.PixelByteCount];

            ChunkPicture.Compose(new ChunkGround(bare, beach, chunkX, 0, ExploredNeighbours.None), fogOnly);
            ChunkPicture.Compose(new ChunkGround(ground, biomes, chunkX, 0, ExploredNeighbours.None), picture);

            foreach ((int x, int y) in Changed(fogOnly, picture))
            {
                Color(fogOnly, x, y).Should().NotBe(MapColors.Rim);
                Color(fogOnly, x, y).A.Should().Be(255);
            }
        }
    }

    // A forest; unless plain, with a lake down one side, a street across it and a house on it.
    private static byte[] Ground(byte[] biomes, bool plain = false)
    {
        byte[] ground = new byte[ChunkPicture.PixelByteCount];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool water = !plain && x >= 24;
                ColorRgba color = water ? new ColorRgba(46, 125, 192, 255) : new ColorRgba(42, 107, 56, 255);
                if (!plain && y == 15)
                {
                    color = MinimapPalette.Paving;
                }
                else if (!plain && x is >= 4 and < 9 && y is >= 4 and < 9)
                {
                    color = MinimapPalette.Roof;
                }

                int o = ((y * Size) + x) * 4;
                ground[o] = color.R;
                ground[o + 1] = color.G;
                ground[o + 2] = color.B;
                ground[o + 3] = 255;
                biomes[(y * Size) + x] = (byte)(water ? BiomeKind.ShallowWater : BiomeKind.AncientForest);
            }
        }

        return ground;
    }

    private static IEnumerable<(int X, int Y)> Changed(byte[] before, byte[] after)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                if (Color(before, x, y) != Color(after, x, y))
                {
                    yield return (x, y);
                }
            }
        }
    }

    private static ColorRgba Color(byte[] pixels, int x, int y)
    {
        int o = ((y * Size) + x) * 4;
        return new ColorRgba(pixels[o], pixels[o + 1], pixels[o + 2], pixels[o + 3]);
    }
}
