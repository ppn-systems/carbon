// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using ChunkSky = Carbon.Desktop.Rendering.World.Sky.ChunkSky;

namespace Carbon.Desktop.Tests;

/// <summary>The sky a town floats over: its rock and water follow the world, it lies on the pixel grid and costs nothing standing still.</summary>
public sealed class TownSkyTests
{
    private const float TileSize = 32f;
    private const float Cell = 1.5f;

    private static readonly ColorRgba[] s_rockColors = [.. Enumerable.Repeat(ColorRgba.White, RockTone.Count)];

    // The south rim of Skyhaven, seen by a camera over its edge.
    private static SkyView SouthEdge(float shift = 0f, float time = 3f, float night = 0f, bool reduceMotion = false) => new(
        new RectangleF((-10f * TileSize) + shift, 38f * TileSize, 20f * TileSize, 16f * TileSize),
        new Vector2(shift, 46f * TileSize), time, night > 0f ? 23f : 11f, night, 0f, TileSize, Cell, Low: false, reduceMotion);

    [Fact]
    public void Rock_UnderTheRim_IsTheSameWhicheverViewSeesIt()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        IslandSky islands = new(new SkyAtlas());
        int compared = 0;
        for (int left = -56; left < 48; left++)
        {
            Dictionary<(int X, int Y), ColorRgba> here = Islands(islands, world, Strip(left, Cell));
            Dictionary<(int X, int Y), ColorRgba> beside = Islands(islands, world, Strip(left + 1, Cell));

            // The cells both views hold, away from their sides.
            (int X, int Y)[] shared = [.. here.Keys.Where(k =>
                k.X * Cell >= (left + 2) * TileSize && k.X * Cell < (left + 6) * TileSize &&
                k.Y * Cell >= 36f * TileSize && k.Y * Cell < 52f * TileSize)];
            compared += shared.Length;
            shared.Where(k => !beside.TryGetValue(k, out ColorRgba color) || color != here[k])
                .Should().BeEmpty("the view starting at column {0} and the one beside it see the same rim", left);
        }

        compared.Should().BeGreaterThan(0, "the walk passes the south rim");
    }

    [Fact]
    public void Rock_LowerEdge_StaysWhereItIsWhileTheCameraZooms()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        IslandSky islands = new(new SkyAtlas());
        const float Closer = 1.2f;

        Dictionary<int, float> far = LowerEdge(Islands(islands, world, Strip(-4, Cell)), Cell);
        Dictionary<int, float> near = LowerEdge(Islands(islands, world, Strip(-4, Closer)), Closer);

        int[] shared = [.. far.Keys.Intersect(near.Keys)];
        shared.Should().NotBeEmpty();
        shared.Where(x => Math.Abs(far[x] - near[x]) > Cell + Closer).Should().BeEmpty();
    }

    [Fact]
    public void OpenSky_PaintsNothingOverABridge()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        for (int y = -25; y <= -23; y++)
        {
            for (int x = 26; x <= 34; x++)
            {
                world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBridge);
            }
        }

        OpenSkyCanvas open = new(new SkyAtlas());
        RecordedCells cells = new();
        SkyView view = SouthEdge() with { Bounds = new RectangleF(22f * TileSize, -29f * TileSize, 18f * TileSize, 11f * TileSize) };
        open.Begin(cells, world, in view);

        open.Fill(view.CellOf(view.Bounds.X), view.CellOf(view.Bounds.Y), view.CellOf(view.Bounds.Width), view.CellOf(view.Bounds.Height), ColorRgba.White);

        cells.Cells.Should().NotBeEmpty();
        cells.Cells.Keys.Where(k => OnBridge((k.X + 0.5f) * Cell, (k.Y + 0.5f) * Cell)).Should().BeEmpty();

        static bool OnBridge(float x, float y) => x >= 26f * TileSize && x < 35f * TileSize && y >= -25f * TileSize && y < -22f * TileSize;
    }

    [Fact]
    public void Fall_OfThreeWaterTilesThatRunOnSlantwise_IsOneSheet()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        SkyAtlas atlas = new();
        ChunkSky sky = atlas.At(world, 0, 0);

        FallBaker.Bake(sky, world, Cell, TileSize);

        int columnsOfATile = (int)MathF.Round(TileSize / Cell);
        Fall fall = sky.Falls.Should().ContainSingle().Which;
        fall.Count.Should().BeInRange((3 * columnsOfATile) - 1, (3 * columnsOfATile) + 2);
        int[] columns = [.. sky.FallColumns.Skip(fall.First).Take(fall.Count).Select(c => c.X)];
        columns.Should().Equal(Enumerable.Range(columns[0], columns.Length), "no gap opens between the tiles");
    }

    [Theory]
    [InlineData(-10, 38)]
    [InlineData(6, 24)]
    [InlineData(-44, 26)]
    public void OpenSky_PaintsNothingOverLand(int left, int top)
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        OpenSkyCanvas open = new(new SkyAtlas());
        RecordedCells cells = new();
        SkyView view = SouthEdge() with { Bounds = new RectangleF(left * TileSize, top * TileSize, 16f * TileSize, 12f * TileSize) };
        open.Begin(cells, world, in view);

        open.Fill(view.CellOf(view.Bounds.X), view.CellOf(view.Bounds.Y), view.CellOf(view.Bounds.Width), view.CellOf(view.Bounds.Height), ColorRgba.White);

        cells.Cells.Should().NotBeEmpty();
        cells.Cells.Keys.Where(k => !IsOpen(world, (k.X + 0.5f) * Cell, (k.Y + 0.5f) * Cell)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    public void Sky_EveryCorner_LiesOnAnArtPixel(float night)
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        TownSky sky = new();
        sky.Advance(0.7f, 0.37f);
        using GeometryCapture capture = new();
        SkyView view = SouthEdge(shift: 7.3f, night: night);

        IReadOnlyList<VertexColor> vertices = capture.Draw(batch =>
        {
            sky.DrawBelow(batch, world, in view);
            sky.DrawAbove(batch, world, new List<PointLight>(64), default);
        });

        vertices.Should().NotBeEmpty();
        vertices.Where(v => !OnGrid(v.Position.X) || !OnGrid(v.Position.Y)).Should().BeEmpty();
    }

    [Fact]
    public void Frame_AfterWarmUp_AllocatesNothing()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);
        TownSky sky = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = new(64);
        AllocationResult window = AllocationProbe.Measure(8, warmupIterations: 60, frame => Frame(sky, capture, world, lights, frame));

        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Fact]
    public void Generator_IsNotAsked_WhileTheViewStandsStill()
    {
        CountingGenerator generator = new(new SkyhavenGenerator());
        ChunkWorld2D world = new(generator, tileSize: TileSize);
        TownSky sky = new();
        using GeometryCapture capture = new();
        List<PointLight> lights = new(64);
        Frame(sky, capture, world, lights, 0);
        int asked = generator.Asked;

        for (int frame = 1; frame < 30; frame++)
        {
            Frame(sky, capture, world, lights, frame);
        }

        asked.Should().BeGreaterThan(0, "the first frame finds the rim");
        generator.Asked.Should().Be(asked);
    }

    [Fact]
    public void Stones_StandStill_UnderReduceMotion()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);

        Dictionary<(int X, int Y), ColorRgba> early = Stones(world, SouthEdge(time: 1f, reduceMotion: true));
        Dictionary<(int X, int Y), ColorRgba> late = Stones(world, SouthEdge(time: 2.4f, reduceMotion: true));

        late.Should().BeEquivalentTo(early);
    }

    [Fact]
    public void Firefly_GoesDarkForAWhile()
    {
        float[] glow = [.. Enumerable.Range(0, 200).Select(i => FireflyGlow.At(i * 0.05f, 1.3f))];

        glow.Should().OnlyContain(g => g == 0f || g == 0.5f || g == 1f);
        glow.Count(g => g == 0f).Should().BeGreaterThan(60, "it is dark nearly half of the time");
    }

    private static void Frame(TownSky sky, GeometryCapture capture, ChunkWorld2D world, List<PointLight> lights, int frame)
    {
        SkyView view = SouthEdge(time: 3f + (frame / 60f));
        lights.Clear();
        capture.Batch.Begin();
        sky.Advance(0.7f, 1f / 60f);
        sky.DrawBelow(capture.Batch, world, in view);
        sky.DrawAbove(capture.Batch, world, lights, default);
        capture.Batch.End();
    }

    // Eight tiles of the south rim from a column on.
    private static SkyView Strip(int left, float cell) => SouthEdge() with
    {
        Bounds = new RectangleF(left * TileSize, 36f * TileSize, 8f * TileSize, 16f * TileSize),
        Cell = cell,
    };

    private static Dictionary<(int X, int Y), ColorRgba> Islands(IslandSky islands, ChunkWorld2D world, SkyView view)
    {
        RecordedCells cells = new();
        islands.Paint(cells, world, in view, SkyTones.At(view.Hour, view.Night, view.Rain).NearCloud);
        return cells.Cells;
    }

    // The lowest painted world coordinate of each stretch of eight units across.
    private static Dictionary<int, float> LowerEdge(Dictionary<(int X, int Y), ColorRgba> cells, float cell) =>
        cells.Keys.Where(k => k.X * cell >= -3f * TileSize && k.X * cell < 3f * TileSize)
            .GroupBy(k => (int)MathF.Floor(k.X * cell / 8f))
            .ToDictionary(g => g.Key, g => g.Max(k => (k.Y + 1) * cell));

    // What grows and floats under the south rim; the falls run whatever the player asks.
    private static Dictionary<(int X, int Y), ColorRgba> Stones(ChunkWorld2D world, SkyView view)
    {
        IslandShapes shapes = new(new SkyAtlas());
        RecordedCells cells = new();
        for (int cx = -2; cx <= 1; cx++)
        {
            HangingPainter.Paint(cells, in view, shapes.At(world, cx, 1, TileSize, Cell), s_rockColors);
        }

        return cells.Cells;
    }

    // Open sky, or a chamfered tile below its slant.
    private static bool IsOpen(ChunkWorld2D world, float x, float y)
    {
        int tileX = (int)MathF.Floor(x / TileSize);
        int tileY = (int)MathF.Floor(y / TileSize);
        return world.Ground.PeekTile(tileX, tileY).Biome == BiomeKind.SkyAbyss
            || (SkyRim.TryAt(world, tileX, tileY, out RimTile rim) && rim.Shape != RimShape.Straight && y >= rim.LipAt(x, TileSize) - Cell);
    }

    private static bool OnGrid(float value) => Math.Abs((value / Cell) - MathF.Round(value / Cell)) < 0.01f;
}
