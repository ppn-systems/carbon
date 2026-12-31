// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The farthest zoom stays within what the terrain atlas holds (prompt 284 D8).</summary>
public sealed class WorldMapZoomLimitTests
{
    [Theory]
    [InlineData(640, 440)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(3840, 1080)]
    public void View_AtTheFarthestZoom_NeverPutsTwoVisibleChunksInOneSlot(int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);
        WorldMapUiState state = new();
        state.Camera.Zoom(-100, layout.MapViewport.Center, in layout, 0.0);

        // Every offset of the view against the chunk grid.
        for (int step = 0; step < Chunk2D.Size; step++)
        {
            state.Camera.Place(new Vector2(step + 0.5f, step + 0.5f));
            (int minX, int minY, int maxX, int maxY) = state.Camera.View(in layout, 9.0).VisibleChunks();

            (maxX - minX + 1).Should().BeLessThanOrEqualTo(WorldMapAtlasSlots.RingSize);
            (maxY - minY + 1).Should().BeLessThanOrEqualTo(WorldMapAtlasSlots.RingSize);
        }
    }

    [Fact]
    public void AdjustZoom_AfterTheViewWasHeldAtTheLimit_ZoomsInAtOnce()
    {
        WorldMapLayout layout = WorldMapLayout.Compute(1280, 720);
        WorldMapUiState state = new();
        state.Camera.Zoom(-100, layout.MapViewport.Center, in layout, 0.0);
        float held = state.Camera.View(in layout, 9.0).RadiusTiles;

        state.Camera.Zoom(1, layout.MapViewport.Center, in layout, 1.0);

        state.Camera.View(in layout, 9.0).RadiusTiles.Should().BeLessThan(held);
    }
}
