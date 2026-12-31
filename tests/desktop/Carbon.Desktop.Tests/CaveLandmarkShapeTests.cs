// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Underground;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: the giant ribs read as a skeleton and the thin fall as water (docs/art/look.md, "Under the ground").</summary>
public sealed class CaveLandmarkShapeTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;

    // The first pair of ribs: its column, how far it reaches and the rows below the back bone.
    private const int FirstPair = 28;
    private const int Reach = 9;
    private const int BelowBone = 9;

    [Fact]
    public void The_hollow_of_the_ribs_has_no_ruler_straight_side()
    {
        RecordedCells cells = new();

        GiantRibsPainter.Paint(cells);

        int left = cells.Cells.Keys.Min(cell => cell.X);
        int right = cells.Cells.Keys.Max(cell => cell.X);
        int[] tops = [.. Enumerable.Range(left, right - left + 1).Select(x => cells.Cells.Keys.Where(cell => cell.X == x).Min(cell => cell.Y))];
        LongestLevel(tops).Should().BeLessThanOrEqualTo(4, "the edge steps every few cells");
        tops.Distinct().Should().HaveCountGreaterThan(2);
    }

    [Fact]
    public void The_ribs_of_a_pair_mirror_each_other_about_the_back_bone()
    {
        RecordedCells cells = new();

        GiantRibsPainter.Paint(cells);

        HashSet<(int Aside, int Row)> bone = [.. cells.Cells
            .Where(cell => IsBone(cell.Value) && cell.Key.Y >= BelowBone && System.Math.Abs(cell.Key.X - FirstPair) <= Reach)
            .Select(cell => (cell.Key.X - FirstPair, cell.Key.Y))];
        bone.Should().NotBeEmpty();
        bone.Should().BeEquivalentTo(bone.Select(cell => (-cell.Aside, cell.Row)));
    }

    [Fact]
    public void Every_thread_of_the_fall_spreads_as_it_drops()
    {
        for (int thread = 0; thread < ThinFallShape.Threads; thread++)
        {
            ThinFallShape.Span(thread, ThinFallShape.Foot).Width
                .Should().BeGreaterThan(ThinFallShape.Span(thread, 0).Width);
        }
    }

    [Fact]
    public void The_fall_pours_over_a_lit_lip_at_the_top_of_its_opening()
    {
        RecordedCells cells = new();

        ThinFallPainter.Paint(cells);

        for (int thread = 0; thread < ThinFallShape.Threads; thread++)
        {
            (int left, int width) = ThinFallShape.Span(thread, 0);
            foreach (int column in Enumerable.Range(left, width))
            {
                IsWater(cells.Cells[(column, 0)]).Should().BeTrue("a thread starts at the top edge");
            }

            (int under, _) = ThinFallShape.Span(thread, 3);
            IsWater(cells.Cells[(under, 3)]).Should().BeTrue("and does not break off under the lip");
        }

        (int first, int firstWidth) = ThinFallShape.Span(0, 0);
        (int second, _) = ThinFallShape.Span(1, 0);
        foreach (int column in Enumerable.Range(first + firstWidth + 1, second - first - firstWidth - 2))
        {
            cells.Cells[(column, 0)].Should().Be(new ColorRgba(0xF0, 0xCA, 0x8C), "lit rock lies between the threads");
        }
    }

    [Fact]
    public void The_pool_of_a_fall_is_baked_on_the_floor_below_its_wall()
    {
        ChunkWorld2D world = new(new CavernWorldGenerator(Seed, 0.0008f, TileSize), tileSize: TileSize);
        CaveLandmark fall = FirstFall(world);
        int chunkX = Chunk2D.ToChunkCoord(fall.TileX + 1);
        int chunkY = Chunk2D.ToChunkCoord(fall.TileY + 1);
        ChunkMeshBuilder builder = new();

        new ChunkGeometryBaker().Bake(builder, world.Chunks.GetOrCreate(chunkX, chunkY), world, art: null);

        float floor = (fall.TileY + 1) * TileSize;
        float left = fall.TileX * TileSize;
        uint water = new ColorRgba(0x4C, 0x86, 0xB8).PackedValue;
        builder.Vertices.ToArray().Should().Contain(vertex =>
            vertex.Color == water && vertex.Position.Y > floor + 4f && vertex.Position.Y <= floor + TileSize &&
            vertex.Position.X >= left && vertex.Position.X <= left + (fall.Width * TileSize));
    }

    private static CaveLandmark FirstFall(ChunkWorld2D world)
    {
        WorldRock rock = new(world);
        for (int square = 0; square < 900; square++)
        {
            if (CaveLandmarks.TryFind(square % 30, square / 30, in rock, out CaveLandmark landmark) && landmark.Kind == CaveLandmarkKind.ThinFall)
            {
                return landmark;
            }
        }

        throw new System.InvalidOperationException("No thin fall near the origin.");
    }

    private static bool IsWater(ColorRgba color) => color.B > color.R;

    // The three values of bone, not the hollow round it.
    private static bool IsBone(ColorRgba color) => color.R > 0x80;

    private static int LongestLevel(int[] values)
    {
        int longest = 0;
        int level = 0;
        for (int i = 0; i < values.Length; i++)
        {
            level = i > 0 && values[i] == values[i - 1] ? level + 1 : 1;
            longest = System.Math.Max(longest, level);
        }

        return longest;
    }
}
