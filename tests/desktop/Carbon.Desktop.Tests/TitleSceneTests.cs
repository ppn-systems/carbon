// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Menu.Backdrop;
using Carbon.Desktop.Menu.Backdrop.Scenery;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The camp behind the menus: complete on its own, on one pixel grid, dim behind the menu and cheap.</summary>
public sealed class TitleSceneTests
{
    // #2A3550, the brightest the middle may be behind the title and the buttons.
    private static readonly float s_calmLimit = CellRaster.Luminance(0x2A, 0x35, 0x50);

    [Theory]
    [InlineData(1280, 720, 3)]
    [InlineData(1920, 1080, 4)]
    [InlineData(2560, 1440, 6)]
    [InlineData(2560, 1080, 4)]
    [InlineData(640, 360, 2)]
    public void Grid_CoversTheWindowWithWholeCells(int width, int height, int cell)
    {
        CellGrid grid = CellGrid.For(width, height);

        grid.Cell.Should().Be(cell);
        (grid.Columns * grid.Cell).Should().BeInRange(width, width + grid.Cell - 1);
        (grid.Rows * grid.Cell).Should().BeInRange(height, height + grid.Cell - 1);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(2560, 1080)]
    [InlineData(960, 720)]
    public void Scene_WithoutSessionOrArt_PaintsEveryCell(int width, int height)
    {
        SceneLayout layout = new(CellGrid.For(width, height));
        CellRaster raster = new(layout);

        raster.Paint(new SceneMoment(0f, 1f, SteadyLight: false));

        for (int y = 0; y < layout.Rows; y++)
        {
            for (int x = 0; x < layout.Columns; x++)
            {
                raster.IsPainted(x, y).Should().BeTrue($"cell {x},{y}");
            }
        }
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1080)]
    [InlineData(960, 720)]
    public void Scene_CalmMiddle_HoldsNothingBrighterThanTheLimit(int width, int height)
    {
        SceneLayout layout = new(CellGrid.For(width, height));
        List<string> bright = [];
        (float Time, float Dusk, float Pointer)[] moments =
            [(0f, 1f, 0f), (7.3f, 0f, 0f), (31f, 0.6f, 1f), (63.5f, 0.2f, -1f), (112f, 0f, 1f), (244.2f, 0f, -1f)];

        foreach ((float time, float dusk, float pointer) in moments)
        {
            CellRaster raster = new(layout);
            raster.Paint(new SceneMoment(time, dusk, SteadyLight: false), pointer);
            for (int y = layout.CalmTop; y < layout.CalmBottom; y++)
            {
                for (int x = layout.CalmLeft; x < layout.CalmRight; x++)
                {
                    if (raster.Brightness(x, y) > s_calmLimit)
                    {
                        bright.Add($"{x},{y} at {time} s: {raster.Brightness(x, y):F0}");
                    }
                }
            }
        }

        bright.Should().BeEmpty($"the menu reads against a dim middle (limit {s_calmLimit:F0}); {bright.Count} cells are not");
    }

    [Fact]
    public void Scene_AtTheStartOfDusk_AlreadyShowsItsStars()
    {
        SceneLayout layout = new(CellGrid.For(1280, 720));
        SceneMoment dusk = new(0f, 1f, SteadyLight: true);
        CellRaster with = new(layout);
        CellRaster without = new(layout);

        with.Paint(dusk);
        without.Paint(dusk, skip: static layer => layer.Painting is StarSky);

        int stars = 0;
        for (int y = 0; y < layout.Horizon / 2; y++)
        {
            for (int x = 0; x < layout.Columns; x++)
            {
                if (with.Brightness(x, y) > without.Brightness(x, y) + 60f)
                {
                    stars++;
                }
            }
        }

        stars.Should().BeGreaterThan(30, "the warm sky of dusk lies under the stars, not over them");
    }

    [Fact]
    public void Parts_OnceWarm_AllocateNothing()
    {
        SceneLayout layout = new(CellGrid.For(1280, 720));
        CountingCanvas canvas = new();
        List<IScenePart> parts = [];
        foreach (SceneLayer layer in TitleScene.Layers)
        {
            if (layer.Part is { } part)
            {
                parts.Add(part);
            }
        }

        TitleSceneClock clock = new();

        AllocationResult window = AllocationProbe.Measure(600, warmupIterations: 600, i =>
        {
            clock.Advance(0.1f, (i % 20 / 10f) - 1f);
            SceneMoment moment = new(clock.Time, clock.Dusk, SteadyLight: false);
            for (int p = 0; p < parts.Count; p++)
            {
                parts[p].Draw(canvas, layout, in moment);
            }
        });

        window.Bytes.Should().Be(0, window.ToString());
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1080)]
    public void Parts_DrawAFrameWithinTheQuadBudget(int width, int height)
    {
        SceneLayout layout = new(CellGrid.For(width, height));
        int most = 0;
        for (float time = 0f; time < 90f; time += 0.7f)
        {
            CountingCanvas canvas = new();
            SceneMoment moment = new(time, 0.5f, SteadyLight: false);
            foreach (SceneLayer layer in TitleScene.Layers)
            {
                layer.Part?.Draw(canvas, layout, in moment);
            }

            most = Math.Max(most, canvas.Count);
        }

        // The stills are one quad each and the art of the fire and the hero is a picture of its own.
        most.Should().BeLessThanOrEqualTo(2400);
    }

    [Fact]
    public void Clock_Still_NeverMovesAndShowsTheNight()
    {
        TitleSceneClock clock = new() { Still = true };
        float time = clock.Time;

        clock.Advance(0.1f, 1f);

        clock.Time.Should().Be(time);
        clock.Dusk.Should().Be(0f);
        clock.Offset(7).Should().Be(0);
    }

    [Fact]
    public void Clock_DuskBecomesNightAndTheNearLayersFollowThePointerMost()
    {
        TitleSceneClock clock = new();
        clock.Dusk.Should().Be(1f);

        for (int i = 0; i < 1000; i++)
        {
            clock.Advance(0.1f, 1f);
        }

        clock.Dusk.Should().Be(0f);
        clock.Offset(0).Should().Be(0);
        clock.Offset(2).Should().Be(-2);
        clock.Offset(7).Should().Be(-7);
    }

    private sealed class CountingCanvas : ICellCanvas
    {
        public int Count { get; private set; }

        public void Fill(int x, int y, int width, int height, ColorRgba color) => this.Count++;
    }
}
