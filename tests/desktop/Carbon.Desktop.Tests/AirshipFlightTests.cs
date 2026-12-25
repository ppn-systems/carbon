// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The film between two worlds and the balloon it shares with the landmark (docs/art/look.md).</summary>
public sealed class AirshipFlightTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    private static readonly float[] s_times = [0f, 0.5f, 1.0f, 1.5f, 2.0f];
    private static readonly FlightSettings s_usual = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
    private static readonly FlightSettings s_still = new(ReduceMotion: true, ReduceFlashes: false, Low: false);

    public void Dispose() => _device.Dispose();

    [Theory]
    [InlineData(1280, 720, true)]
    [InlineData(1600, 900, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(3440, 1440, false)]
    public void Film_UntilTheCloudsSweep_CoversEveryCellWholly(int width, int height, bool ascending)
    {
        FlightView view = new(CellGrid.For(width, height), FlightPalette.Day, MoonPhase.FullMoon);
        FlightRaster stage = new(view);
        FlightScene scene = new();

        for (float t = 0f; t < FlightTimeline.SweepStart; t += 1f / 30f)
        {
            FlightMoment moment = FlightTimeline.At(FlightTimeline.Duration - t, ascending, in s_usual);
            stage.BeginFrame();
            scene.Compose(stage, in view, in moment, ascending, in s_usual, t);

            stage.Shown.Should().Be((0, view.Rows, 1f), "no frame before the sweep shows the world, at {0} s", t);
            FirstGap(stage.Film).Should().BeNull("at {0} s", t);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeLine_BeginsClosed_PlaysAndEndsWithEverythingGone(bool ascending)
    {
        FlightMoment start = FlightTimeline.At(FlightTimeline.Duration, ascending, in s_usual);
        start.BankPart.Should().Be(0f);
        start.BankAlpha.Should().Be(1f);

        FlightMoment[] moments = [.. s_times.Select(t => FlightTimeline.At(FlightTimeline.Duration - t, ascending, in s_usual))];
        if (ascending)
        {
            moments[0].BalloonHeight.Should().BeApproximately(0.72f, 0.001f);
            moments[^1].BalloonHeight.Should().BeApproximately(0.34f, 0.01f);
            moments[1].Dip.Should().BePositive("the balloon dips before it climbs");
            moments.Select(m => m.Rise).Should().BeInDescendingOrder("the land sinks away").And.HaveElementAt(0, 1f);
            moments.Select(m => m.IslandDrop).Should().BeInAscendingOrder("the island comes down");
            moments[^1].IslandDrop.Should().Be(1f);
        }
        else
        {
            moments[0].BalloonHeight.Should().BeApproximately(0.30f, 0.001f);
            moments[^1].BalloonHeight.Should().BeApproximately(0.66f, 0.01f);
            moments.Select(m => m.Rise).Should().BeInAscendingOrder("the land rises into view").And.HaveElementAt(0, 0f);
            moments[^1].Rise.Should().Be(1f);
            moments.Should().OnlyContain(m => m.IslandDrop == 0f);
        }

        moments.Should().OnlyContain(m => Math.Abs(m.Sway) <= 3 && Math.Abs(m.Lean) <= 1);

        FlightMoment end = FlightTimeline.At(0f, ascending, in s_usual);
        end.BankAlpha.Should().Be(0f);
        end.Sweep.Should().Be(1f);
        end.FilmAlpha.Should().Be(0f);
        end.CaptionShown.Should().Be(0f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TimeLine_ReducedMotion_MovesNothingAndOnlyFades(bool ascending)
    {
        FlightMoment first = FlightTimeline.At(FlightTimeline.Duration, ascending, in s_still);
        List<FlightMoment> all = [.. Enumerable.Range(0, 44).Select(i => FlightTimeline.At(FlightTimeline.Duration - (i * 0.05f), ascending, in s_still))];

        all.Should().OnlyContain(m =>
            m.BalloonHeight == first.BalloonHeight && m.Dip == 0 && m.Sway == 0 && m.Lean == 0 && m.Rise == first.Rise &&
            m.IslandDrop == first.IslandDrop && m.BankPart == 0f && m.CloudSeconds == 0f && m.Sweep == 0f);
        first.BankAlpha.Should().Be(1f);
        all[^1].BankAlpha.Should().Be(0f);
        FlightTimeline.At(0f, ascending, in s_still).FilmAlpha.Should().Be(0f);
    }

    [Theory]
    [InlineData(240)]
    [InlineData(150)]
    public void Sky_NeighbouringBands_AreJoinedByDitherAndNeverJump(int rows)
    {
        const int Columns = 32;
        for (int x = 0; x < Columns; x++)
        {
            for (int y = 1; y < rows; y++)
            {
                Math.Abs(SkyBands.At(x, y, rows) - SkyBands.At(x, y - 1, rows)).Should().BeLessThanOrEqualTo(1, "row {0}", y);
            }
        }

        for (int band = 0; band < FlightPalette.Bands - 1; band++)
        {
            Enumerable.Range(0, rows)
                .Should().Contain(
                    y => Enumerable.Range(0, Columns).Any(x => SkyBands.At(x, y, rows) == band) &&
                         Enumerable.Range(0, Columns).Any(x => SkyBands.At(x, y, rows) == band + 1),
                    "bands {0} and {1} stand mixed in the rows between them", band, band + 1);
        }
    }

    [Fact]
    public void Balloon_Moored_IsTheSameCellsAsTheOneInFlight()
    {
        const float Art = 1.5f;
        using GeometryCapture capture = new();
        capture.Batch.MinLineThickness = Art;
        int perQuad = capture.Draw(batch => batch.FillRectangle(new RectangleF(0f, 0f, 1f, 1f), ColorRgba.White)).Count;
        AirshipBalloonRenderer renderer = new();
        List<PointLight> lights = [];
        (int, int)[] balloons = [(4, 4)];

        IReadOnlyList<VertexColor> moored = capture.Draw(batch =>
            renderer.Draw(batch, balloons, lights, 32f, -1000f, 1000f, -1000f, 1000f, 0f, night: 0f, rain: 0f, still: true));

        lights.Should().ContainSingle("the burner is the only light");
        CellPicture flight = new(120, 120);
        BalloonPose pose = new(0, false, 0, false);
        BalloonPainter.PaintBack(flight, 60, 100, in pose);
        BalloonPainter.PaintFront(flight, 60, 100, in pose);

        // The moored balloon stands elsewhere and larger: find it by its pennant's pole, the highest cell of both.
        Dictionary<(int X, int Y), uint> cells = Cells(moored, perQuad, Art);
        (int left, int high) = Top(cells.Keys);
        (int flightLeft, int flightHigh) = Top(Painted(flight));
        int envelope = 100 + BalloonShape.BurnerRow - 6;
        List<(int X, int Y)> compared = [.. Painted(flight).Where(c => c.Y < envelope)];
        compared.Should().HaveCountGreaterThan(1000);
        foreach ((int x, int y) in compared)
        {
            cells.GetValueOrDefault((x - flightLeft + left, y - flightHigh + high))
                .Should().Be(flight.Color(x, y), "cell ({0}, {1}) of the envelope", x, y);
        }
    }

    [Fact]
    public void Stills_AreLetInOneAFrame()
    {
        FlightStillLedger ledger = new();
        IFlightPainting first = new SkyPainting();
        IFlightPainting second = new SkyPainting();

        ledger.BeginFrame();
        ledger.TryPaint(first).Should().BeTrue();
        ledger.TryPaint(second).Should().BeFalse("one still a frame");
        ledger.BeginFrame();
        ledger.TryPaint(first).Should().BeFalse("it is painted");
        ledger.TryPaint(second).Should().BeTrue();
        ledger.Forget();
        ledger.BeginFrame();
        ledger.TryPaint(first).Should().BeTrue("a new flight paints its own");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flight_AfterItsStillsArePainted_AllocatesNothingAFrame(bool ascending)
    {
        GraphicsDevice device = _device;
        using SpriteBatch sprites = new(device);
        using NineSliceUiSkin skin = NineSliceUiSkin.Load(device);
        using Texture2D texture = new(device.Gl, device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(texture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        using AirshipFlight flight = new();
        StillWorld world = new();
        FlightRequest request = new(
            device, VectorArtLibrary.LoadOrDefault(), world, sprites, skin, font, Matrix4x4.Identity, (1280, 720), (1280, 720))
        {
            Time = 1f,
            Hour = 12f,
            Settings = s_usual,
        };

        // The flight runs through its moving parts: the bank, the balloon, the sweep and the caption.
        void Frame(int i) => flight.Render(in request, FlightTimeline.Duration - (i % 43 * 0.05f), ascending);
        AllocationResult result = AllocationProbe.Measure(86, 86, Frame);

        result.Bytes.Should().Be(0L, result.ToString());
    }

    [Fact]
    public void MooredBalloon_DrawsWithoutAllocating()
    {
        using GeometryCapture capture = new();
        capture.Batch.MinLineThickness = 1.5f;
        AirshipBalloonRenderer renderer = new();
        List<PointLight> lights = new(8);
        (int, int)[] balloons = [(4, 4)];
        capture.Batch.Begin();

        AllocationResult result = AllocationProbe.Measure(64, 64, i =>
        {
            lights.Clear();
            renderer.Draw(capture.Batch, balloons, lights, 32f, -1000f, 1000f, -1000f, 1000f, i * 0.1f, 1f, 0.5f, still: false);
            capture.Batch.End();
            capture.Batch.Begin();
        });
        capture.Batch.End();

        result.Bytes.Should().Be(0L, result.ToString());
    }

    private static (int X, int Y)? FirstGap(CellPicture film)
    {
        for (int y = 0; y < film.Rows; y++)
        {
            for (int x = 0; x < film.Columns; x++)
            {
                if (!film.IsOpaque(x, y))
                {
                    return (x, y);
                }
            }
        }

        return null;
    }

    private static IEnumerable<(int X, int Y)> Painted(CellPicture picture)
    {
        for (int y = 0; y < picture.Rows; y++)
        {
            for (int x = 0; x < picture.Columns; x++)
            {
                if (picture.Color(x, y) != 0)
                {
                    yield return (x, y);
                }
            }
        }
    }

    // The highest row, and in it the leftmost cell; only the balloon's own cells reach that high.
    private static (int X, int Y) Top(IEnumerable<(int X, int Y)> cells) => cells.OrderBy(c => c.Y).ThenBy(c => c.X).First();

    // What the batch holds, as balloon cells of two art pixels: the last colour wins, as it does on screen.
    private static Dictionary<(int X, int Y), uint> Cells(IReadOnlyList<VertexColor> vertices, int perQuad, float art)
    {
        float cell = art * 2f;
        float originX = vertices.Min(v => v.Position.X);
        float originY = vertices.Min(v => v.Position.Y);
        Dictionary<(int X, int Y), uint> cells = [];
        for (int quad = 0; quad < vertices.Count; quad += perQuad)
        {
            VertexColor[] corners = [.. vertices.Skip(quad).Take(perQuad)];
            if (corners[0].Color == 0)
            {
                continue;
            }

            for (int y = (int)MathF.Round((corners.Min(v => v.Position.Y) - originY) / cell); y < (int)MathF.Round((corners.Max(v => v.Position.Y) - originY) / cell); y++)
            {
                for (int x = (int)MathF.Round((corners.Min(v => v.Position.X) - originX) / cell); x < (int)MathF.Round((corners.Max(v => v.Position.X) - originX) / cell); x++)
                {
                    cells[(x, y)] = corners[0].Color;
                }
            }
        }

        return cells;
    }
}
