// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The sky a town floats over: its rock and water follow the world, it lies on the pixel grid and costs nothing standing still.</summary>
public sealed class TownSkyTests
{
    private const float TileSize = 32f;
    private const float Cell = 1.5f;

    // The south rim of Skyhaven, seen by a camera over its edge.
    private static SkyView SouthEdge(float shift = 0f, float time = 3f, float night = 0f, bool reduceMotion = false) => new(
        new RectangleF((-10f * TileSize) + shift, 38f * TileSize, 20f * TileSize, 16f * TileSize),
        new Vector2(shift, 46f * TileSize), time, night > 0f ? 23f : 11f, night, 0f, TileSize, Cell, Low: false, reduceMotion);

    [Fact]
    public void Rock_UnderTheRim_IsTheSameWhicheverViewSeesIt()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), tileSize: TileSize);

        Dictionary<(int X, int Y), ColorRgba> here = Rock(world, SouthEdge());
        Dictionary<(int X, int Y), ColorRgba> moved = Rock(world, SouthEdge(shift: TileSize));
        (int X, int Y)[] shared = [.. here.Keys.Where(k => k.X * Cell >= -8f * TileSize && k.X * Cell < 9f * TileSize)];

        shared.Should().NotBeEmpty("the view holds the south rim");
        shared.Should().OnlyContain(k => moved.ContainsKey(k) && moved[k] == here[k]);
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
            sky.DrawAbove(batch, world, new List<PointLight>(64));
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
        for (int frame = 0; frame < 8; frame++)
        {
            Frame(sky, capture, world, lights, frame);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int frame = 0; frame < 8; frame++)
        {
            Frame(sky, capture, world, lights, frame);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0L);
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

        Dictionary<(int X, int Y), ColorRgba> early = Rock(world, SouthEdge(time: 1f, reduceMotion: true));
        Dictionary<(int X, int Y), ColorRgba> late = Rock(world, SouthEdge(time: 2.4f, reduceMotion: true));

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
        sky.DrawAbove(capture.Batch, world, lights);
        capture.Batch.End();
    }

    private static Dictionary<(int X, int Y), ColorRgba> Rock(ChunkWorld2D world, SkyView view)
    {
        SkyAtlas atlas = new();
        RockBaker baker = new();
        RockPainter painter = new();
        RecordedCells cells = new();
        painter.Tint(view.Hour, view.Night);
        for (int cy = 0; cy <= 1; cy++)
        {
            for (int cx = -2; cx <= 1; cx++)
            {
                ChunkSky sky = atlas.At(world, cx, cy);
                baker.Bake(sky, world, view.Cell, view.TileSize);
                painter.Paint(cells, in view, sky);
            }
        }

        return cells.Cells;
    }

    // Open sky, or a chamfered tile below its slant.
    private static bool IsOpen(ChunkWorld2D world, float x, float y)
    {
        int tileX = (int)MathF.Floor(x / TileSize);
        int tileY = (int)MathF.Floor(y / TileSize);
        return world.PeekTileAtWorld(tileX, tileY).Biome == BiomeKind.SkyAbyss
            || (SkyRim.TryAt(world, tileX, tileY, out RimTile rim) && rim.Shape != RimShape.Straight && y >= rim.LipAt(x, TileSize) - Cell);
    }

    private static bool OnGrid(float value) => Math.Abs((value / Cell) - MathF.Round(value / Cell)) < 0.01f;
}
