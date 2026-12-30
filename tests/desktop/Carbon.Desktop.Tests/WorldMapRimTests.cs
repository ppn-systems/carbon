// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An arrow on the rim of the plot covers neither the legend's button nor its card (prompt 307 D8).</summary>
public sealed class WorldMapRimTests
{
    private const float Inset = 16f;

    [Theory]
    [InlineData(false, -500f, 40f)] // left, level with the button's lower edge
    [InlineData(false, -500f, -500f)] // the corner
    [InlineData(false, 40f, -500f)] // above the button
    [InlineData(true, -500f, 120f)] // left, beside the open card
    public void Clamp_KeepsAnArrowClearOfTheLegend(bool open, float x, float y)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(1280, 720);
        WorldMapPlot plot = WorldMapPlot.For(in layout, default, new WorldMapUiState { ShowLegend = open });
        Vector2 beyond = new(plot.Area.X + x, plot.Area.Y + y);

        Vector2 at = WorldMapRim.Clamp(in plot, beyond, Inset);

        RectangleF legend = plot.Legend;
        bool covers = at.X - Inset < legend.Right && at.X + Inset > legend.X && at.Y - Inset < legend.Bottom && at.Y + Inset > legend.Y;
        covers.Should().BeFalse($"an arrow at {at} lies on the legend at {legend.X},{legend.Y}..{legend.Right},{legend.Bottom}");
        plot.Contains(at, Inset - 0.5f).Should().BeTrue();
    }
}
