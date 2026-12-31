// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where puddles lie, how they fill and dry, and the ring a drop makes in one (prompt 304 D5, D7).</summary>
public sealed class PuddleTests
{
    private const float Tile = 32f;

    [Fact]
    public void A_puddle_lies_on_open_level_land_only()
    {
        ChunkWorld2D world = World();
        int found = 0;
        for (int sy = -20; sy < 20; sy++)
        {
            for (int sx = -20; sx < 20; sx++)
            {
                if (!PuddlePlaces.TryFind(world, sx, sy, out PuddleSpot spot))
                {
                    continue;
                }

                found++;
                byte level = world.Ground.PeekTile(TileOf(spot.Middle.X), TileOf(spot.Middle.Y)).HeightLevel;
                Vector2 end = spot.Corner + (new Vector2(spot.Columns, spot.Rows) * PuddleSpot.Cell);
                for (int ty = TileOf(spot.Corner.Y); ty <= TileOf(end.Y); ty++)
                {
                    for (int tx = TileOf(spot.Corner.X); tx <= TileOf(end.X); tx++)
                    {
                        MapTile tile = world.Ground.PeekTile(tx, ty);
                        tile.IsDryGround.Should().BeTrue();
                        tile.HeightLevel.Should().Be(level);
                        SnowLand.Is(tile.Biome).Should().BeFalse();
                        tile.Biome.Should().NotBe(BiomeKind.DuneDesert).And.NotBe(BiomeKind.BeachSand);
                    }
                }
            }
        }

        found.Should().BeGreaterThan(100, "about half of the open squares hold one");
    }

    [Theory]
    [InlineData(StructureKind.WoodWall)]
    [InlineData(StructureKind.Campfire)]
    public void A_thing_built_on_a_puddle_takes_it_away(StructureKind built)
    {
        ChunkWorld2D world = World();
        (int sx, int sy, PuddleSpot spot) = First(world);

        world.Buildings.ForcePlaceStructure(TileOf(spot.Middle.X), TileOf(spot.Middle.Y), built);

        PuddlePlaces.TryFind(world, sx, sy, out _).Should().BeFalse();
    }

    [Fact]
    public void Paving_keeps_its_puddle()
    {
        ChunkWorld2D world = World();
        (int sx, int sy, PuddleSpot spot) = First(world);

        world.Buildings.ForcePlaceStructure(TileOf(spot.Middle.X), TileOf(spot.Middle.Y), StructureKind.StoneFloor);

        PuddlePlaces.TryFind(world, sx, sy, out _).Should().BeTrue();
    }

    [Fact]
    public void A_drying_puddle_never_gains_a_cell()
    {
        (_, _, PuddleSpot spot) = First(World());
        PuddleShape shape = new();
        bool[] before = new bool[spot.Columns * spot.Rows];
        shape.Fill(in spot, 1f);
        int full = Cells(shape, spot, before);
        int last = full;

        for (float level = 0.95f; level >= 0f; level -= 0.05f)
        {
            shape.Fill(in spot, level);
            bool[] now = new bool[before.Length];
            int cells = Cells(shape, spot, now);
            for (int i = 0; i < now.Length; i++)
            {
                (!now[i] || before[i]).Should().BeTrue($"cell {i} at level {level:F2}");
            }

            cells.Should().BeLessThanOrEqualTo(last);
            (before, last) = (now, cells);
        }

        full.Should().BeGreaterThan(spot.Columns * spot.Rows / 2);
        last.Should().Be(0);
    }

    [Fact]
    public void A_puddle_stands_after_thirty_seconds_of_rain()
    {
        (_, _, PuddleSpot spot) = First(World());
        PuddleShape shape = new();

        shape.Fill(in spot, GroundWeather.Dry.After(30f, GroundWeather.OrdinaryRain, 12f, false).Puddles);

        Cells(shape, spot, new bool[spot.Columns * spot.Rows]).Should().BeGreaterThan(10);
    }

    [Fact]
    public void A_drop_in_a_puddle_makes_a_ring_inside_it()
    {
        (_, _, PuddleSpot spot) = First(World());
        PuddleShape shape = new();
        shape.Fill(in spot, 1f);
        using HeadlessGeometry geometry = new();
        int rings = 0;

        for (int row = 0; row < shape.Rows; row++)
        {
            ulong water = shape.Row(row);
            if (!PuddleShape.TryTakeRun(ref water, out int from, out _))
            {
                continue;
            }

            // At the edge of the water, where a wide ring would leave it.
            Vector2 at = spot.Corner + (new Vector2(from + 0.5f, row + 0.5f) * PuddleSpot.Cell);
            geometry.Clear();
            RainSplashes.DrawPuddleRing(geometry.Batch, in spot, shape, at, 0.9f);
            rings += geometry.VertexCount > 0 ? 1 : 0;
            foreach (Carbon.Graphics.Batching.Vertices.VertexColor vertex in geometry.Vertices)
            {
                float column = (vertex.Position.X - spot.Corner.X) / PuddleSpot.Cell;
                float line = (vertex.Position.Y - spot.Corner.Y) / PuddleSpot.Cell;
                (Inside(shape, column - 0.01f, line - 0.01f) || Inside(shape, column - 0.01f, line + 0.01f)
                    || Inside(shape, column + 0.01f, line - 0.01f) || Inside(shape, column + 0.01f, line + 0.01f)).Should().BeTrue();
            }
        }

        rings.Should().BePositive();
    }

    [Fact]
    public void A_puddles_bank_lies_two_cells_deep_along_its_upper_edge()
    {
        (_, _, PuddleSpot spot) = First(World());
        PuddleShape shape = new();
        shape.Fill(in spot, 1f);
        int top = Enumerable.Range(0, shape.Rows).First(row => shape.Row(row) != 0UL);
        int column = BitOperations.TrailingZeroCount(shape.Row(top) & shape.Row(top + 1));
        uint bank = new ColorRgba(0x12, 0x16, 0x28, 150).PackedValue;
        using GeometryCapture capture = new();

        VertexColor[] drawn = [.. capture.Draw(batch => PuddlePainter.Draw(batch, in spot, shape, ColorRgba.White, 0f, 0f))
            .Where(vertex => vertex.Color == bank)];

        Vector2 second = spot.Corner + (new Vector2(column + 0.5f, top + 1.5f) * PuddleSpot.Cell);
        drawn.Chunk(4).Should().Contain(
            quad => quad.Min(v => v.Position.X) < second.X && quad.Max(v => v.Position.X) > second.X
                && quad.Min(v => v.Position.Y) < second.Y && quad.Max(v => v.Position.Y) > second.Y,
            "the bank is mirrored two cells deep");
    }

    [Fact]
    public void A_column_of_water_two_cells_high_keeps_its_lit_lip()
    {
        (_, _, PuddleSpot spot) = First(World());
        PuddleShape shape = new();
        (int column, int top) = TwoCellsHigh(spot, shape);
        uint bank = new ColorRgba(0x12, 0x16, 0x28, 150).PackedValue;
        uint alpha = new ColorRgba(0, 0, 0, 255).PackedValue;
        uint lit = new ColorRgba(0, 0, 0, 110).PackedValue;
        using GeometryCapture capture = new();

        VertexColor[] drawn = [.. capture.Draw(batch => PuddlePainter.Draw(batch, in spot, shape, ColorRgba.White, 0f, 0f))];

        Vector2 second = spot.Corner + (new Vector2(column + 0.5f, top + 1.5f) * PuddleSpot.Cell);
        VertexColor[][] over = [.. drawn.Chunk(4).Where(
            quad => quad.Min(v => v.Position.X) < second.X && quad.Max(v => v.Position.X) > second.X
                && quad.Min(v => v.Position.Y) < second.Y && quad.Max(v => v.Position.Y) > second.Y)];
        over.Should().Contain(quad => (quad[0].Color & alpha) == lit, "the lowest cell is lit");
        over.Should().NotContain(quad => quad[0].Color == bank, "the bank stays one cell deep there");
    }

    // Fills the puddle ever fuller until some column of it holds exactly two cells, and gives that column and its top.
    private static (int Column, int Top) TwoCellsHigh(in PuddleSpot spot, PuddleShape shape)
    {
        for (float level = 1f; level > PuddleShape.Dry; level -= 0.01f)
        {
            shape.Fill(in spot, level);
            for (int row = 0; row < shape.Rows; row++)
            {
                ulong two = shape.Row(row) & shape.Row(row + 1) & ~shape.Row(row - 1) & ~shape.Row(row + 2);
                if (two != 0UL)
                {
                    return (BitOperations.TrailingZeroCount(two), row);
                }
            }
        }

        throw new InvalidOperationException("No column of two cells.");
    }

    private static bool Inside(PuddleShape shape, float column, float row) => shape.Holds((int)MathF.Floor(column), (int)MathF.Floor(row));

    private static int Cells(PuddleShape shape, in PuddleSpot spot, bool[] into)
    {
        int cells = 0;
        for (int row = 0; row < spot.Rows; row++)
        {
            for (int column = 0; column < spot.Columns; column++)
            {
                if (shape.Holds(column, row))
                {
                    into[(row * spot.Columns) + column] = true;
                    cells++;
                }
            }
        }

        return cells;
    }

    private static (int X, int Y, PuddleSpot Spot) First(ChunkWorld2D world)
    {
        for (int sy = 0; sy < 40; sy++)
        {
            for (int sx = 0; sx < 40; sx++)
            {
                if (PuddlePlaces.TryFind(world, sx, sy, out PuddleSpot spot))
                {
                    return (sx, sy, spot);
                }
            }
        }

        throw new InvalidOperationException("No puddle near the start.");
    }

    private static int TileOf(float world) => (int)MathF.Floor(world / Tile);

    private static ChunkWorld2D World() => new(new ProceduralWorldGenerator(1337UL), Tile);
}
