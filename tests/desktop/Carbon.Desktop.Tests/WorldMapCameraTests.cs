// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The view of the World Map eases, holds the tile under the cursor and is what a click hits (prompt 307 D5).</summary>
public sealed class WorldMapCameraTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ManualClock _clock = new();
    private readonly WorldMapModalWidget _widget;
    private readonly WorldMapUiState _state = new();
    private readonly ExploredMap _archive = new(string.Empty);
    private readonly IWorldTerrainView _world = Substitute.For<IWorldTerrainView>();

    public WorldMapCameraTests()
    {
        _widget = WorldMaps.Widget(Substitute.For<IGraphicsDevice>(), _world, _clock);
        _world.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32f));
        _state.Camera.Place(new Vector2(40f, -12f));
    }

    private static WorldMapLayout Layout => WorldMapLayout.Compute(Width, Height);

    private double Now => _clock.GetElapsedTime(0).TotalSeconds;

    public void Dispose() => _widget.Dispose();

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void The_tile_under_the_cursor_stays_there_through_a_zoom(int notches)
    {
        WorldMapLayout layout = Layout;
        Vector2 cursor = new(layout.MapViewport.X + 150f, layout.MapViewport.Y + 320f);
        (float x, float y) = _state.Camera.View(in layout, this.Now).ScreenToTile(cursor);
        float opened = _state.Camera.Radius;

        _ = _widget.HandleWheel(notches, cursor, _state, _archive.Pins, _archive.Way, Width, Height).Should().BeTrue();

        float last = opened;
        for (int frame = 0; frame <= 12; frame++)
        {
            WorldMapView view = _state.Camera.View(in layout, this.Now);
            (float atX, float atY) = view.ScreenToTile(cursor);
            atX.Should().BeApproximately(x, 0.01f, $"frame {frame}");
            atY.Should().BeApproximately(y, 0.01f, $"frame {frame}");
            MathF.Abs(view.RadiusTiles - opened).Should().BeGreaterThanOrEqualTo(MathF.Abs(last - opened) - 0.001f);
            last = view.RadiusTiles;
            _clock.Advance(TimeSpan.FromMilliseconds(16));
        }

        last.Should().BeApproximately(_state.Camera.Radius, 0.001f, "the step is over after 160 ms");
        _state.Camera.Radius.Should().BeApproximately(opened * MathF.Pow(WorldMapCamera.ZoomStep, -notches), 0.01f);
    }

    [Fact]
    public void Zoom_AStepDuringAStep_AddsToWhatIsWanted()
    {
        WorldMapLayout layout = Layout;
        float opened = _state.Camera.Radius;

        _state.Camera.Zoom(1, layout.MapViewport.Center, in layout, this.Now);
        _clock.Advance(TimeSpan.FromMilliseconds(40));
        _state.Camera.Zoom(1, layout.MapViewport.Center, in layout, this.Now);

        _state.Camera.Radius.Should().BeApproximately(opened * WorldMapCamera.ZoomStep * WorldMapCamera.ZoomStep, 0.01f);
    }

    [Fact]
    public void A_click_during_a_zoom_hits_the_pin_that_is_shown()
    {
        WorldMapLayout layout = Layout;
        MapPinEntry pin = _archive.Pins.Add(100f, 20f, MapPinIconKind.Home, "Camp")!;
        _state.Camera.Zoom(1, layout.MapViewport.Center, in layout, this.Now);
        _clock.Advance(TimeSpan.FromMilliseconds(50));
        WorldMapView shown = _state.Camera.View(in layout, this.Now);
        Vector2 at = shown.Project(pin.TileX, pin.TileY);

        this.Press(at, down: true);
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        this.Press(at, down: false);

        _state.SelectedPinId.Should().Be(pin.Id);
        _state.Camera.View(in layout, this.Now).RadiusTiles.Should().Be(shown.RadiusTiles, "the press stopped the zoom");
    }

    [Theory]
    [InlineData(60f, true)]
    [InlineData(4000f, false)]
    public void GlideTo_GlidesWithinAPlotAndJumpsFurther(float away, bool glides)
    {
        WorldMapLayout layout = Layout;
        Vector2 from = _state.Camera.Centre;

        _state.Camera.GlideTo(from + new Vector2(away, 0f), in layout, this.Now);
        _clock.Advance(TimeSpan.FromMilliseconds(80));

        float at = _state.Camera.View(in layout, this.Now).CenterTileX;
        if (glides)
        {
            at.Should().BeGreaterThan(from.X).And.BeLessThan(from.X + away);
        }
        else
        {
            at.Should().Be(from.X + away);
        }
    }

    [Fact]
    public void A_zoom_button_during_a_glide_keeps_where_the_glide_was_going()
    {
        WorldMapLayout layout = Layout;
        Vector2 wanted = _state.Camera.Centre + new Vector2(60f, 20f);
        _state.Camera.GlideTo(wanted, in layout, this.Now);
        _clock.Advance(TimeSpan.FromMilliseconds(40));

        this.Press(layout.ZoomInButton.Center, down: true);
        _clock.Advance(TimeSpan.FromMilliseconds(500));

        _state.Camera.Centre.Should().Be(wanted);
        _state.Camera.View(in layout, this.Now).CenterTileX.Should().Be(wanted.X);
    }

    private void Press(Vector2 at, bool down) => _widget.HandleInput(
        at, leftClickPressed: down, leftMouseDown: down, rightClickPressed: false, _state, _archive.Pins, _archive.Way, _world, Width, Height);
}
