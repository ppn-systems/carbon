// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How a flight looks and moves (docs/art/look.md, "The balloon and the flight").</summary>
public sealed class FlightLookTests
{
    // The rows from the balloon's middle down to the foot of its basket.
    private const int MiddleToFoot = 41;

    private static readonly FlightSettings s_usual = new(ReduceMotion: false, ReduceFlashes: false, Low: false);
    private static readonly FlightSettings s_still = new(ReduceMotion: true, ReduceFlashes: false, Low: false);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_layer_of_a_flight_travels_the_same_way_at_its_own_speed(bool ascending)
    {
        FlightView view = View(SkyPalette.Day, 1280, 720);
        float[] ways = [.. new[] { FlightBankLayer.Far, FlightBankLayer.Middle, FlightBankLayer.Near }.Select(layer =>
            FlightBankDrift.Offset(layer, layer, 0, view.Rows, 1f, ascending).X - FlightBankDrift.Offset(layer, layer, 0, view.Rows, 0f, ascending).X)];
        float island = DistantIslandPath.Place(in view, 0, 1f, ascending).X - DistantIslandPath.Place(in view, 0, 0f, ascending).X;
        float birds = FlockPath.Place(in view, 0, 1f, ascending).X - FlockPath.Place(in view, 0, 0f, ascending).X;

        int stream = FlightHeading.Stream(ascending);
        ways.Append(island).Append(birds).Should().OnlyContain(way => Math.Sign(way) == stream);
        ways.Select(MathF.Abs).Should().BeInAscendingOrder("the farther a layer, the slower").And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(3440, 1440)]
    public void The_land_grows_on_the_way_down_and_never_shows_an_edge(int width, int height)
    {
        FlightView view = View(SkyPalette.Day, width, height);
        foreach (bool ascending in new[] { false, true })
        {
            foreach (LandDepth depth in Enum.GetValues<LandDepth>())
            {
                List<StillBox> boxes = [.. Enumerable.Range(0, 44).Select(i =>
                    LandPlacement.Place(in view, FlightTimeline.At(FlightTimeline.Duration - (i * 0.05f), ascending, in s_usual).Land, depth, low: false))];

                boxes.Should().OnlyContain(b => b.X <= 0 && b.X + b.Width >= view.Columns && b.Y + b.Height >= view.Rows);
                boxes.Should().OnlyContain(b => b.Width >= view.Grid.LayerColumns && b.Width <= (int)MathF.Ceiling(view.Grid.LayerColumns * LandPlacement.Largest));
                IEnumerable<int> widths = boxes.Select(b => b.Width);
                if (ascending)
                {
                    widths.Should().BeInDescendingOrder("it shrinks on the way up");
                }
                else
                {
                    widths.Should().BeInAscendingOrder("it grows on the way down");
                }

                (boxes.Max(b => b.Width) - boxes.Min(b => b.Width)).Should().BePositive();
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_film_without_rain_has_wind_and_no_drops(bool ascending)
    {
        CellPicture dry = Frame(View(SkyPalette.Day, 1280, 720), 1f, ascending, in s_usual);
        CellPicture wet = Frame(View(SkyPalette.Rain, 1280, 720), 1f, ascending, in s_usual);

        Count(dry, WindPainter.Head.PackedValue).Should().BePositive();
        Count(dry, RainSteps.Drop.PackedValue).Should().Be(0);
        Count(wet, RainSteps.Drop.PackedValue).Should().BePositive();
        Count(wet, WindPainter.Head.PackedValue).Should().Be(0);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_still_film_moves_nothing(bool ascending, bool rain)
    {
        FlightView view = View(rain ? SkyPalette.Rain : SkyPalette.Day, 1280, 720);
        CellPicture early = Frame(view, 0.5f, ascending, in s_still);
        CellPicture late = Frame(view, 1.2f, ascending, in s_still);

        Differences(early, late).Should().Be(0);
        Count(early, WindPainter.Head.PackedValue).Should().Be(0);
        Count(early, FlockPainter.Belly.PackedValue).Should().Be(0, "no bird is in flight");
    }

    [Fact]
    public void A_film_with_reduced_flashes_burns_all_the_way()
    {
        FlightView view = View(SkyPalette.Day, 1280, 720);
        FlightSettings spared = new(ReduceFlashes: true);

        // On the way down the burner breathes: it burns at 0.4 s and rests at 1.0 s.
        Differences(Frame(view, 0.4f, false, in s_usual), Frame(view, 0.4f, false, in spared)).Should().Be(0);
        Differences(Frame(view, 1.0f, false, in s_usual), Frame(view, 1.0f, false, in spared)).Should().BePositive();
    }

    [Theory]
    [InlineData(1280, 720, true)]
    [InlineData(1280, 720, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(3440, 1440, false)]
    public void NearBanks_AsTheyPass_CoverTheHeroOnlyAMoment(int width, int height, bool ascending)
    {
        const float Step = 1f / 30f;
        FlightView view = View(SkyPalette.Day, width, height);
        FlightBankPainter banks = new();
        float covered = 0f;
        float longest = 0f;
        for (float t = FlightTimeline.BankOpen; t < FlightTimeline.SweepStart; t += Step)
        {
            FlightMoment moment = FlightTimeline.At(FlightTimeline.Duration - t, ascending, in s_usual);
            CellPicture picture = new(view.Columns, view.Rows);
            banks.Paint(picture, in view, FlightBankLayer.Near, FlightBankLayer.Near, moment.Travel, ascending);
            int x = view.Columns / 2;
            int foot = (int)MathF.Round(moment.Vessel.Height * view.Rows) + MiddleToFoot + moment.Vessel.Dip;
            (int painted, int all) = (0, 0);
            for (int row = foot - 28; row < Math.Min(view.Rows, foot - 10); row++)
            {
                for (int column = x - 10; column < x + 10; column++)
                {
                    all++;
                    painted += picture.Color(column, row) != 0 ? 1 : 0;
                }
            }

            covered = painted * 3 > all ? covered + Step : 0f;
            longest = MathF.Max(longest, covered);
        }

        longest.Should().BeLessThanOrEqualTo(0.3f);
    }

    [Fact]
    public void The_burner_light_at_night_stays_soft()
    {
        using GeometryCapture capture = new();
        capture.Batch.MinLineThickness = 1.5f;
        AirshipBalloonRenderer renderer = new();
        List<PointLight> lights = [];
        (int, int)[] balloons = [(4, 4)];
        for (float time = 0f; time < 6f; time += 0.1f)
        {
            capture.Draw(batch => renderer.Draw(batch, balloons, lights, 32f, -1000f, 1000f, -1000f, 1000f, time, 1f, 0f, still: false, steady: false));
        }

        lights.Should().OnlyContain(light => light.Radius <= 125f && light.Intensity <= 0.6f);
        lights.Select(light => light.Intensity).Distinct().Should().HaveCountGreaterThan(1, "it breathes with the burner");
    }

    private static FlightView View(SkyPalette palette, int width, int height) =>
        new(CellGrid.For(width, height), new FlightLight(palette, 12f, MoonPhase.FullMoon, LampsLit: false));

    // A frame of a film, with every still picture it asks for already painted.
    private static CellPicture Frame(FlightView view, float elapsed, bool ascending, in FlightSettings settings)
    {
        FlightRaster stage = new(view);
        FlightScene scene = new();
        FlightMoment moment = FlightTimeline.At(FlightTimeline.Duration - elapsed, ascending, in settings);
        for (int i = 0; i < 8; i++)
        {
            stage.BeginFrame();
            scene.Compose(stage, in view, in moment, ascending, in settings, elapsed);
        }

        return stage.Film;
    }

    private static int Count(CellPicture picture, uint color) =>
        Enumerable.Range(0, picture.Rows).Sum(y => Enumerable.Range(0, picture.Columns).Count(x => picture.Color(x, y) == color));

    private static int Differences(CellPicture one, CellPicture other) =>
        Enumerable.Range(0, one.Rows).Sum(y => Enumerable.Range(0, one.Columns).Count(x => one.Color(x, y) != other.Color(x, y)));
}
