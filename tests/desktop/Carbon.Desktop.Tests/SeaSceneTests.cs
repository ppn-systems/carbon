// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Diagnostics;
using Carbon.Desktop.Rendering.World.SeaPlaces;
using Carbon.Maps.Landmarks.Places;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Desktop.Tests;

/// <summary>How a wreck and a temple are laid into the bed of the sea (ADR-211 D7).</summary>
public sealed class SeaSceneTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(PlaceKind.Shipwreck)]
    [InlineData(PlaceKind.SunkenTemple)]
    public void Place_RunsOutIntoTheWater_ShortOfTheEdgesOfItsPicture(PlaceKind kind)
    {
        for (int i = 0; i < 24; i++)
        {
            Stopwatch watch = Stopwatch.StartNew();
            SeaPicture picture = SeaSceneComposer.Place(kind, i * 977, i * -613);
            output.WriteLine($"{kind} {i}: {picture.Runs.Length} runs in {watch.Elapsed.TotalMilliseconds:0.0} ms");

            foreach (ref readonly SeaRun run in picture.Runs)
            {
                ((int)run.X).Should().BeGreaterThan(0, "a cut edge would show as a straight line");
                (run.X + run.Width).Should().BeLessThan(picture.Width);
                ((int)run.Y).Should().BeInRange(1, picture.Height - 2);
            }
        }
    }

    [Fact]
    public void Place_IsTheSameForItsTile_AndItsGroundAnotherElsewhere()
    {
        SeaPicture here = SeaSceneComposer.Place(PlaceKind.Shipwreck, 10, 20);
        SeaPicture again = SeaSceneComposer.Place(PlaceKind.Shipwreck, 10, 20);
        SeaPicture there = SeaSceneComposer.Place(PlaceKind.Shipwreck, 4000, -900);

        again.Runs.ToArray().Should().Equal(here.Runs.ToArray());
        there.Runs.ToArray().Should().NotEqual(here.Runs.ToArray());
    }

    [Fact]
    public void Chest_LiesInItsSilt()
    {
        SeaPicture chest = SeaSceneComposer.Chest(3, 4);
        HashSet<SeaInk> inks = [];
        foreach (ref readonly SeaRun run in chest.Runs)
        {
            inks.Add(run.Ink);
        }

        inks.Should().Contain([SeaInk.Gold, SeaInk.Silt]);
    }
}
