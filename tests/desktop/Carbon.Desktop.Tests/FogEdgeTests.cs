// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Explored land that borders the unexplored is eaten by a ragged edge (prompt 307 D2).</summary>
public sealed class FogEdgeTests
{
    private const int Size = Chunk2D.Size;

    public static TheoryData<int> Borders => new() { 0, 1, 2, 3 };

    [Theory]
    [MemberData(nameof(Borders))]
    public void Compose_OneSideUnexplored_EatsThreeToThirteenTilesThereAndNothingElse(int side)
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

            eaten.Should().BeInRange(EdgeWave.MinDepth, EdgeWave.MaxDepth, $"column {along}");
            Color(picture, tile(along, eaten)).Should().Be(MapColors.Ink, "one tile of ink lines the land");
            for (int depth = EdgeWave.MaxDepth + 1; depth < Size; depth++)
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
        IsClear(picture, (EdgeWave.MaxDepth, 0)).Should().BeFalse();
        IsClear(picture, (0, EdgeWave.MaxDepth)).Should().BeFalse();
        IsClear(picture, (Size - 1, 0)).Should().BeFalse();
        IsClear(picture, (0, Size - 1)).Should().BeFalse();
    }

    [Fact]
    public void The_edge_of_the_land_has_no_straight_run_over_eight_tiles()
    {
        // A block of explored chunks: walk in from each side of it and note where the land begins.
        const int Block = 6;

        // A place beside each side holds the edge back there, which must not rule it straight.
        const int Last = (Block * Size) - 1;
        MapLandmark[] places =
        [
            new(60, 6, MapLandmarkKind.RiverVillage), new(130, Last - 6, MapLandmarkKind.CaveEntrance),
            new(6, 90, MapLandmarkKind.MountainShrine), new(Last - 6, 120, MapLandmarkKind.RiverVillage),
        ];
        for (int side = 0; side < 4; side++)
        {
            // The columns along the very ends run down the other side's edge and have no first tile of their own.
            List<int> edge = [];
            for (int along = FogEdge.Limit; along < (Block * Size) - FogEdge.Limit; along++)
            {
                int depth = 0;
                while (depth < Size && IsUnderBlock(side, along, depth, Block, places))
                {
                    depth++;
                }

                edge.Add(depth);
            }

            int run = 1;
            for (int i = 1; i < edge.Count; i++)
            {
                run = edge[i] == edge[i - 1] ? run + 1 : 1;
                run.Should().BeLessThanOrEqualTo(8, $"side {side} is straight up to tile {i}");
            }

            edge.Min().Should().BeGreaterThanOrEqualTo(1, $"side {side}");
            edge.Max().Should().BeInRange(EdgeWave.MaxDepth - 3, EdgeWave.MaxDepth, "the bays go deep and never past the limit");
        }
    }

    [Fact]
    public void Two_chunks_meet_without_a_step_at_the_edge_and_at_a_corner()
    {
        // The explored land is chunk rows 0 and 1 of columns 0 and 1; each tile is asked of the chunk it is in and of those beside it.
        static bool Explored(int x, int y) => x is 0 or 1 && y is 0 or 1;
        for (int ty = 0; ty < 2 * Size; ty++)
        {
            for (int tx = 0; tx < 2 * Size; tx++)
            {
                (int cx, int cy) = (tx / Size, ty / Size);
                bool own = FogEdge.IsUnder(tx - (cx * Size), ty - (cy * Size), cx, cy, Around(Explored, cx, cy));
                foreach ((int nx, int ny) in new[] { (cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1), (cx + 1, cy + 1), (cx - 1, cy - 1) })
                {
                    int lx = tx - (nx * Size);
                    int ly = ty - (ny * Size);
                    bool near = lx >= -InkEdge.Band && ly >= -InkEdge.Band && lx < Size + InkEdge.Band && ly < Size + InkEdge.Band;
                    if (near && Explored(nx, ny))
                    {
                        FogEdge.IsUnder(lx, ly, nx, ny, Around(Explored, nx, ny)).Should().Be(own, $"tile {tx},{ty} seen from {nx},{ny}");
                    }
                }
            }
        }
    }

    [Fact]
    public void IsUnder_NoSideExplored_LeavesTheMiddleAndRoundsTheCorners()
    {
        FogEdge.IsUnder(Size / 2, Size / 2, 0, 0, ExploredNeighbours.None).Should().BeFalse();
        ExploredNeighbours north = ExploredNeighbours.All & ~(ExploredNeighbours.NorthWest | ExploredNeighbours.North | ExploredNeighbours.NorthEast);
        ExploredNeighbours west = ExploredNeighbours.All & ~(ExploredNeighbours.NorthWest | ExploredNeighbours.West | ExploredNeighbours.SouthWest);
        static int FirstLand(ExploredNeighbours explored) => Enumerable.Range(0, Size).First(i => !FogEdge.IsUnder(i, i, 0, 0, explored));

        int sharp = System.Math.Max(FirstLand(north), FirstLand(west));
        FirstLand(ExploredNeighbours.None).Should().BeGreaterThanOrEqualTo(sharp + 2, "the corner is cut round, not left as two edges meet");
    }

    [Fact]
    public void Compose_APlaceAtTheEdge_KeepsPaintedGroundUnderItsSign()
    {
        MapLandmark[] places = [new MapLandmark(10, 6, MapLandmarkKind.RiverVillage)];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool nearPlace = ((x - 10) * (x - 10)) + ((y - 6) * (y - 6)) <= PlaceClearance.Radius * PlaceClearance.Radius;
                if (nearPlace && y >= PlaceClearance.Allowed)
                {
                    FogEdge.IsUnder(x, y, 0, 0, ExploredNeighbours.All & ~ExploredNeighbours.North, places).Should().BeFalse($"{x},{y}");
                }
            }
        }
    }

    [Theory]
    [InlineData(PlaceClearance.Radius, true)]
    [InlineData(PlaceClearance.Radius + 1, false)]
    [InlineData(20, false)]
    public void Holds_APlaceKeepsACornerSharpOnlyWithinItsClearance(int away, bool holds) =>
        PlaceClearance.Holds(away, 0, [new MapLandmark(0, 0, MapLandmarkKind.RiverVillage)]).Should().Be(holds);

    [Fact]
    public void Compose_SameGround_GivesTheSamePicture() =>
        Compose(9, 9, ExploredNeighbours.East).Should().Equal(Compose(9, 9, ExploredNeighbours.East));

    private static ExploredNeighbours Around(Func<int, int, bool> explored, int cx, int cy)
    {
        ExploredNeighbours around = ExploredNeighbours.None;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && explored(cx + dx, cy + dy))
                {
                    around |= ExploredNeighbourOrder.At(dx, dy);
                }
            }
        }

        return around;
    }

    // Whether the tile `depth` steps in from a side of a block of explored chunks is eaten.
    private static bool IsUnderBlock(int side, int along, int depth, int block, MapLandmark[] places)
    {
        int last = (block * Size) - 1;
        (int x, int y) = side switch { 0 => (along, depth), 1 => (along, last - depth), 2 => (depth, along), _ => (last - depth, along) };
        bool Explored(int cx, int cy) => cx >= 0 && cy >= 0 && cx < block && cy < block;
        return FogEdge.IsUnder(x % Size, y % Size, x / Size, y / Size, Around(Explored, x / Size, y / Size), places);
    }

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
