// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What moves on a map and what holds it still (prompt 284 D2 and D5).</summary>
public sealed class MapMotionTests
{
    [Theory]
    [InlineData(true, false, GraphicsQuality.High)]
    [InlineData(false, true, GraphicsQuality.High)]
    [InlineData(false, false, GraphicsQuality.Low)]
    public void StillMap_TheHeroIsTheSameAtTwoTimes(bool reduceMotion, bool reduceFlashes, GraphicsQuality quality)
    {
        DisplaySettings display = new() { ReduceMotion = reduceMotion, ReduceFlashes = reduceFlashes };
        bool still = MapLook.IsStill(display, quality);
        still.Should().BeTrue();
        MapLook early = new(0.3f, still);
        MapLook late = new(9.1f, still);

        this.Hero(late, sinceOpened: 5f).Should().Equal(this.Hero(early, sinceOpened: 0.1f));
    }

    [Fact]
    public void MovingMap_TheRingPulses()
    {
        MapLook early = new(0.3f, Still: false);
        MapLook late = new(9.1f, Still: false);

        this.Hero(late, sinceOpened: 5f).Should().NotEqual(this.Hero(early, sinceOpened: 5f));
    }

    [Fact]
    public void OpenedMap_ARingClosesOnTheHero_ForTheFirstMomentsOnly()
    {
        MapLook look = new(2f, Still: false);

        this.Hero(look, sinceOpened: 0.1f).Count.Should().BeGreaterThan(this.Hero(look, sinceOpened: 1f).Count);
    }

    private IReadOnlyList<(Vector2, uint)> Hero(MapLook look, float sinceOpened)
    {
        using GeometryCapture capture = new();
        List<(Vector2, uint)> drawn = [];
        foreach (VertexColor vertex in capture.Draw(batch => WorldMapMarkPainter.Draw(
            batch, [new MapMark(MapMarkKind.Hero, MapMarkRank.Hero, new Vector2(100f, 100f), new Vector2(12f))], in look, sinceOpened)))
        {
            drawn.Add((vertex.Position, vertex.Color));
        }

        return drawn;
    }
}
