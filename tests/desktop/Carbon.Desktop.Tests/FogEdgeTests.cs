// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Explored land that borders the unexplored is eaten by a ragged edge (prompt 284 D2).</summary>
public sealed class FogEdgeTests
{
    private const int Size = Chunk2D.Size;

    public static TheoryData<int> Borders => new() { 0, 1, 2, 3 };

    [Theory]
    [MemberData(nameof(Borders))]
    public void Compose_OneSideUnexplored_EatsTwoToSixTilesThereAndNothingElse(int side)
    {
        (ExploredNeighbours missing, Func<int, int, (int X, int Y)> tile) = side switch
        {
            0 => (ExploredNeighbours.North, (Func<int, int, (int, int)>)((along, depth) => (along, depth))),
            1 => (ExploredNeighbours.South, (along, depth) => (along, Size - 1 - depth)),
            2 => (ExploredNeighbours.West, (along, depth) => (depth, along)),
            _ => (ExploredNeighbours.East, (along, depth) => (Size - 1 - depth, along)),
        };
        byte[] picture = Compose(5, -3, ExploredNeighbours.All & ~missing);

        for (int along = 0; along < Size; along++)
        {
            int eaten = 0;
            while (IsClear(picture, tile(along, eaten)))
            {
                eaten++;
            }

            eaten.Should().BeInRange(FogEdge.MinDepth, FogEdge.MaxDepth, $"column {along}");
            Color(picture, tile(along, eaten)).Should().Be(MapColors.Rim, "one tile of rim lines the land");
            for (int depth = FogEdge.MaxDepth + 1; depth < Size; depth++)
            {
                IsClear(picture, tile(along, depth)).Should().BeFalse("the fog comes from that side alone");
            }
        }
    }

    [Fact]
    public void IsUnder_TwoChunksSideBySide_EatTheSameTiles()
    {
        // The chunk on the left calls the first column of the right one "x = Size".
        ExploredNeighbours left = ExploredNeighbours.West | ExploredNeighbours.East | ExploredNeighbours.South | ExploredNeighbours.SouthWest | ExploredNeighbours.SouthEast;
        ExploredNeighbours right = ExploredNeighbours.West | ExploredNeighbours.East | ExploredNeighbours.South | ExploredNeighbours.SouthWest | ExploredNeighbours.SouthEast;
        for (int ly = 0; ly < Size; ly++)
        {
            FogEdge.IsUnder(Size, ly, 4, 0, left).Should().Be(FogEdge.IsUnder(0, ly, 5, 0, right), $"row {ly}");
            FogEdge.IsUnder(-1, ly, 5, 0, right).Should().Be(FogEdge.IsUnder(Size - 1, ly, 4, 0, left), $"row {ly}");
        }
    }

    [Fact]
    public void Compose_UnexploredCorner_EatsThatCornerOnly()
    {
        byte[] picture = Compose(0, 0, ExploredNeighbours.All & ~ExploredNeighbours.NorthWest);

        IsClear(picture, (0, 0)).Should().BeTrue("a corner is included");
        IsClear(picture, (FogEdge.MaxDepth, 0)).Should().BeFalse();
        IsClear(picture, (0, FogEdge.MaxDepth)).Should().BeFalse();
        IsClear(picture, (Size - 1, 0)).Should().BeFalse();
        IsClear(picture, (0, Size - 1)).Should().BeFalse();
    }

    [Fact]
    public void Compose_SameGround_GivesTheSamePicture() =>
        Compose(9, 9, ExploredNeighbours.East).Should().Equal(Compose(9, 9, ExploredNeighbours.East));

    private static byte[] Compose(int chunkX, int chunkY, ExploredNeighbours explored)
    {
        byte[] ground = new byte[ChunkPicture.PixelByteCount];
        Array.Fill(ground, (byte)200);
        byte[] biomes = new byte[Size * Size];
        Array.Fill(biomes, (byte)BiomeKind.BeachSand); // no signs on a beach
        byte[] picture = new byte[ChunkPicture.PixelByteCount];
        ChunkPicture.Compose(new ChunkGround(ground, biomes, chunkX, chunkY, explored), picture);
        return picture;
    }

    private static bool IsClear(byte[] picture, (int X, int Y) tile) => picture[(((tile.Y * Size) + tile.X) * 4) + 3] == 0;

    private static ColorRgba Color(byte[] picture, (int X, int Y) tile)
    {
        int o = ((tile.Y * Size) + tile.X) * 4;
        return new ColorRgba(picture[o], picture[o + 1], picture[o + 2], picture[o + 3]);
    }
}
