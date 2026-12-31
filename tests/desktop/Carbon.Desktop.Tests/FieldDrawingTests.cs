// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Farming;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Farming;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The field of soil and crops (prompt 187): the rim and the wet of the soil, plants on the art grid that lean with the
/// wind, the spray of a sprinkler, the limits on vertices and no allocation per frame.
/// </summary>
public sealed class FieldDrawingTests : IDisposable
{
    private const float Tile = 32f;
    private const float Pixel = 1.5f;
    private const float Slack = 0.001f;

    // The nearest of the three zoom presets, which a new player has.
    private const float DefaultZoom = 2.4f;

    private static readonly Vector2 s_origin = new(Tile * 3f, Tile * 6f);
    private static readonly CropKind[] s_crops = [.. Enum.GetValues<CropKind>().Where(crop => crop != CropKind.None)];
    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    private readonly GeometryCapture _capture = new();

    public FieldDrawingTests() => _capture.Batch.MinLineThickness = Pixel;

    public void Dispose() => _capture.Dispose();

    [Fact]
    public void Rim_InAllSixteenNeighbourCases_StandsOnlyOnSidesWithoutAPlot()
    {
        for (int mask = 0; mask < 16; mask++)
        {
            PlotSides neighbours = (PlotSides)mask;

            // The rim is at most two cells deep and longer than that; clods keep clear of the edges.
            List<Box> rim = [.. this.Soil(Plot(watered: false), neighbours).Where(box => box.Width > 2.5f * Pixel || box.Height > 2.5f * Pixel)];
            bool north = rim.Any(box => box.Width > box.Height && Near(box.Top, s_origin.Y));
            bool south = rim.Any(box => box.Width > box.Height && Near(box.Bottom, s_origin.Y + Tile));
            bool west = rim.Any(box => box.Height > box.Width && Near(box.Left, s_origin.X));
            bool east = rim.Any(box => box.Height > box.Width && Near(box.Right, s_origin.X + Tile));

            north.Should().Be(!neighbours.HasFlag(PlotSides.North), "mask {0}", neighbours);
            south.Should().Be(!neighbours.HasFlag(PlotSides.South), "mask {0}", neighbours);
            west.Should().Be(!neighbours.HasFlag(PlotSides.West), "mask {0}", neighbours);
            east.Should().Be(!neighbours.HasFlag(PlotSides.East), "mask {0}", neighbours);
        }
    }

    [Fact]
    public void Wet_OfTwoNeighbours_MeetsWithoutASeam()
    {
        Box left = this.WetOf(Plot(watered: true, minutes: 30), s_origin, PlotSides.East);
        Box right = this.WetOf(Plot(watered: true, minutes: 30), s_origin + new Vector2(Tile, 0f), PlotSides.West);

        left.Right.Should().Be(s_origin.X + Tile);
        right.Left.Should().Be(left.Right);
    }

    [Fact]
    public void Wet_OnOpenSides_StaysOffTheTwoRimCells()
    {
        float rim = 2f * FieldCell.Of(_capture.Batch);

        Box wet = this.WetOf(Plot(watered: true, minutes: 30), s_origin, PlotSides.None);

        wet.Left.Should().BeApproximately(s_origin.X + rim, Slack);
        wet.Top.Should().BeApproximately(s_origin.Y + rim, Slack);
        wet.Right.Should().BeApproximately(s_origin.X + Tile - rim, Slack);
        wet.Bottom.Should().BeApproximately(s_origin.Y + Tile - rim, Slack);
    }

    [Theory]
    [InlineData(1, false, false, 20f)]
    [InlineData(2, false, false, Tile)]
    [InlineData(1, true, false, Tile)]
    [InlineData(1, false, true, Tile)]
    [InlineData(0, true, false, Tile)]
    public void Wet_InItsLastMinute_KeepsOnlyTheMiddle(int minutes, bool rained, bool sprinkled, float side)
    {
        FarmPlotView plot = Plot(watered: true, minutes) with { Rained = rained, Sprinkled = sprinkled };

        Box wet = this.WetOf(plot, s_origin, PlotSides.North | PlotSides.East | PlotSides.South | PlotSides.West);

        wet.Width.Should().BeApproximately(side, Slack);
        wet.Height.Should().BeApproximately(side, Slack);
        ((wet.Left + wet.Right) * 0.5f).Should().BeApproximately(s_origin.X + (Tile * 0.5f), Slack);
    }

    [Theory]
    [InlineData(720)]
    [InlineData(900)]
    [InlineData(1080)]
    public void Cells_OfEveryCrop_AreWholeArtPixelsOnTheGridInsideTheTile(int windowHeight)
    {
        float pixel = PixelArtPolicy.MinLineWorldWidth(PixelArtPolicy.AutoScale(windowHeight), DefaultZoom);
        _capture.Batch.MinLineThickness = pixel;
        foreach (CropKind crop in s_crops)
        {
            for (int stage = 0; stage <= FarmingRules.RipeStage; stage++)
            {
                foreach (float time in new[] { Calm(s_origin), Gusty(s_origin) })
                {
                    foreach (Box box in this.Crops(Plot(watered: false) with { Crop = crop, Stage = stage, StageShare = 0.6f }, time, still: false))
                    {
                        foreach (float edge in new[] { box.Left, box.Right, box.Top, box.Bottom })
                        {
                            (edge / pixel).Should().BeApproximately(MathF.Round(edge / pixel), 0.01f, "{0} {1}", crop, stage);
                        }

                        box.Left.Should().BeGreaterThanOrEqualTo(s_origin.X - Slack, "{0} {1}", crop, stage);
                        box.Right.Should().BeLessThanOrEqualTo(s_origin.X + Tile + Slack, "{0} {1}", crop, stage);
                        box.Top.Should().BeGreaterThanOrEqualTo(s_origin.Y - Slack, "{0} {1}", crop, stage);
                        box.Bottom.Should().BeLessThanOrEqualTo(s_origin.Y + Tile + Slack, "{0} {1}", crop, stage);
                    }
                }
            }
        }
    }

    [Fact]
    public void Wind_WithoutAGust_LeavesThePictureAsItIs()
    {
        FarmPlotView plot = Plot(watered: false) with { Stage = 2 };
        float calm = Calm(s_origin);

        this.Crops(plot, calm + 0.4f, still: false).Should().Equal(this.Crops(plot, calm, still: false));
    }

    [Fact]
    public void Wind_InAGust_MovesOnlyUpperRowsByOneCell()
    {
        foreach (CropKind crop in s_crops)
        {
            FarmPlotView plot = Plot(watered: false) with { Crop = crop, Stage = 2 };
            List<Box> calm = [.. this.Crops(plot, Calm(s_origin), still: false)];
            List<Box> gusty = [.. this.Crops(plot, Gusty(s_origin), still: false)];

            gusty.Should().HaveSameCount(calm);
            List<int> moved = [.. Enumerable.Range(0, calm.Count).Where(i => calm[i] != gusty[i])];
            moved.Should().NotBeEmpty("{0} leans", crop);
            moved.Count.Should().BeLessThan(calm.Count, "the foot of {0} stands", crop);
            moved.Should().OnlyContain(i => gusty[i] == calm[i].Moved(Pixel, 0f));
        }
    }

    [Fact]
    public void Wind_OnLow_MovesNothing()
    {
        _capture.Batch.MinLineThickness = 0f;
        FarmPlotView plot = Plot(watered: false) with { Stage = 2 };

        this.Crops(plot, Gusty(s_origin), still: true).Should().Equal(this.Crops(plot, Calm(s_origin), still: true));
    }

    [Fact]
    public void Spray_AtEveryTime_KeepsItsCellsAndChangesOnlyTheirAlpha()
    {
        IReadOnlyList<VertexColor> first = this.Spray(0f, still: false);
        IReadOnlyList<VertexColor> later = this.Spray(0.2f, still: false);

        first.Should().HaveCount(8 * 3 * 4);
        later.Select(v => (v.Position.X, v.Position.Y)).Should().Equal(first.Select(v => (v.Position.X, v.Position.Y)));
        later.Select(Alpha).Should().NotEqual(first.Select(Alpha));
        first.Concat(later).Select(Alpha).Should().OnlyContain(a => a >= 40 && a <= 200);
    }

    [Fact]
    public void Spray_Still_ShowsEveryCellSteady()
    {
        this.Spray(0f, still: true).Select(Alpha).Should().OnlyContain(a => a == 120);
        this.Spray(0.2f, still: true).Should().Equal(this.Spray(0f, still: true));
    }

    [Theory]
    [InlineData(0f, 0, 200)]
    [InlineData(0.2f, 1, 200)]
    [InlineData(0.4f, 2, 200)]
    public void SprayPulse_Cells_LightUpOneAfterTheOtherOutward(float time, int cell, int alpha) =>
        ((int)SprayPulse.AlphaOf(time + 0.0001f, jet: 0, cell, cells: 3, still: false)).Should().BeInRange(alpha - 1, alpha);

    [Fact]
    public void Vertices_OfAPlot_StayWithinTheBudget()
    {
        int inside = 0;
        int alone = 0;
        foreach (CropKind crop in s_crops)
        {
            for (int stage = 0; stage <= FarmingRules.RipeStage; stage++)
            {
                FarmPlotView plot = Plot(watered: true, minutes: 30) with { Crop = crop, Stage = stage, StageShare = 0.6f };
                inside = Math.Max(inside, this.VerticesOf(plot, PlotSides.North | PlotSides.East | PlotSides.South | PlotSides.West));
                alone = Math.Max(alone, this.VerticesOf(plot, PlotSides.None));
            }
        }

        // Three plants drawn about eleven cells square each (prompt 383): 508 inside a field and 556 alone, measured.
        inside.Should().BeLessThanOrEqualTo(520);
        alone.Should().BeLessThanOrEqualTo(570);
    }

    [Fact]
    public void Field_OfSixtyPlots_StaysWithinItsBudgetAndAllocatesNothing()
    {
        (FarmPlotStore store, ChunkWorld2D world) = Field(columns: 10, rows: 6);
        RectangleF view = new(0f, 0f, Tile * 16f, Tile * 10f);
        GeometryBatch batch = _capture.Batch;

        _capture.Draw(b => FarmPlotRenderer.Draw(b, store, world, in view, 0d, 1f, default)).Count.Should().BeInRange(60 * 12, 20_500);

        AllocationResult result;
        batch.Begin();
        result = AllocationProbe.Measure(600, 60, i =>
        {
            FarmPlotRenderer.Draw(batch, store, world, in view, 0d, i / 60f, new WindField(i / 60f, 0f));
            batch.Flush();
        });
        batch.End();

        result.Bytes.Should().Be(0, result.ToString());
    }

    [Fact]
    public void Field_OutOfView_DrawsNothing()
    {
        (FarmPlotStore store, ChunkWorld2D world) = Field(columns: 3, rows: 3);
        RectangleF view = new(Tile * 40f, Tile * 40f, Tile * 4f, Tile * 4f);

        _capture.Draw(b => FarmPlotRenderer.Draw(b, store, world, in view, 0d, 0f, default)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(StructureKind.Sprinkler)]
    [InlineData(StructureKind.SteelSprinkler)]
    public void Bed_OfASprinklerAgainstAPlot_IsBakedAndOneOnGrassIsNot(StructureKind sprinkler)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(11UL));
        world.Buildings.ForcePlaceStructure(3, 4, sprinkler);
        world.Buildings.ForcePlaceStructure(9, 4, sprinkler);
        world.Buildings.ForcePlaceStructure(10, 4, StructureKind.FarmPlot);

        ChunkMeshBuilder alone = new();
        SprinklerBedBaker.Bake(alone, 3, 4, 3 * Tile, 4 * Tile, world, Tile, art: null);
        ChunkMeshBuilder beside = new();
        SprinklerBedBaker.Bake(beside, 9, 4, 9 * Tile, 4 * Tile, world, Tile, art: null);

        alone.VertexCount.Should().Be(0);
        beside.VertexCount.Should().Be(7 * 4, "the wet of the bed and the six rows of the damp patch");
    }

    [Fact]
    public void Rim_OfAPlot_DoesNotFormAgainstASprinklerBed()
    {
        (FarmPlotStore store, ChunkWorld2D world) = Field(columns: 1, rows: 1);
        world.Buildings.ForcePlaceStructure(1, 0, StructureKind.Sprinkler);
        RectangleF view = new(0f, 0f, Tile * 3f, Tile * 3f);

        IEnumerable<Box> drawn = Boxes(_capture.Draw(b => FarmPlotRenderer.Draw(b, store, world, in view, 0d, 0f, default)));

        // A rim between the two would be a tall narrow block that ends or starts on the edge they share.
        drawn.Where(box => box.Height > 8f * Pixel && box.Width <= 2.5f * Pixel)
            .Should().NotContain(box => MathF.Abs(box.Right - Tile) < 2f * Pixel || MathF.Abs(box.Left - Tile) < 2f * Pixel);
    }

    private static (FarmPlotStore Store, ChunkWorld2D World) Field(int columns, int rows)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(11UL));
        FarmPlotStore store = new() { Rules = s_rules };
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                world.Buildings.ForcePlaceStructure(x, y, StructureKind.FarmPlot);
                int i = (y * columns) + x;
                CropKind crop = s_crops[i % s_crops.Length];
                using FarmPlotsChangedEvent packet = new()
                {
                    Plots = [new FarmPlotWire { TileX = x, TileY = y, Crop = crop, GrownSeconds = s_rules.GrowSeconds(crop) * (i % 4) / 3, WateredSeconds = 1800 }],
                };
                store.Apply(packet, 0d);
            }
        }

        return (store, world);
    }

    private static FarmPlotView Plot(bool watered, int minutes = 0) => new(3, 6, CropKind.Wheat, 1, watered, WaterMinutes: minutes);

    private static float Calm(Vector2 at) => ((-MathF.PI / 2f) + (at.X * 0.0045f) + (at.Y * 0.0015f) + MathF.Tau) / 0.9f;

    private static float Gusty(Vector2 at) => ((MathF.PI / 2f) + (at.X * 0.0045f) + (at.Y * 0.0015f)) / 0.9f;

    private static bool Near(float a, float b) => MathF.Abs(a - b) < Slack;

    private static int Alpha(VertexColor vertex) => (int)(vertex.Color >> 24);

    private static IEnumerable<Box> Boxes(IReadOnlyList<VertexColor> vertices) =>
        vertices.Chunk(4).Select(quad => new Box(quad.Min(v => v.Position.X), quad.Min(v => v.Position.Y), quad.Max(v => v.Position.X), quad.Max(v => v.Position.Y)));

    private IEnumerable<Box> Soil(FarmPlotView plot, PlotSides neighbours) =>
        Boxes(_capture.Draw(batch => FieldSoil.Draw(batch, in plot, neighbours, s_origin, Tile)));

    private Box WetOf(FarmPlotView plot, Vector2 origin, PlotSides neighbours)
    {
        uint wet = GeometryCapture.Packed(FieldSoil.Wet);
        IReadOnlyList<VertexColor> drawn = _capture.Draw(batch => FieldSoil.Draw(batch, in plot, neighbours, origin, Tile));
        return Boxes([.. drawn.Where(v => v.Color == wet)]).Single();
    }

    private IReadOnlyList<Box> Crops(FarmPlotView plot, float time, bool still) =>
        [.. Boxes(_capture.Draw(batch => PlotCrops.Draw(batch, in plot, s_origin, Tile, new WindField(time, 0f), still)))];

    private IReadOnlyList<VertexColor> Spray(float time, bool still) =>
        _capture.Draw(batch => SprinklerSpray.Draw(batch, s_origin, 1, Tile, time, still));

    private int VerticesOf(FarmPlotView plot, PlotSides neighbours) => _capture.Draw(batch =>
    {
        FieldSoil.Draw(batch, in plot, neighbours, s_origin, Tile);
        PlotCrops.Draw(batch, in plot, s_origin, Tile, default, still: false);
    }).Count;

    private readonly record struct Box(float Left, float Top, float Right, float Bottom)
    {
        public float Width => this.Right - this.Left;

        public float Height => this.Bottom - this.Top;

        public Box Moved(float x, float y) => new(this.Left + x, this.Top + y, this.Right + x, this.Bottom + y);
    }
}
