// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An open world map and the minimap draw a frame of explored land without allocating (prompt 284).</summary>
[Collection("GameText")]
public sealed class MapAllocationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly Matrix4x4 s_projection = Matrix4x4.CreateOrthographicOffCenter(0f, Width, Height, 0f, -1f, 1f);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly ExploredMap _archive = new(string.Empty);

    public MapAllocationTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);

        ChunkWorld2D chunkWorld = new(new ProceduralWorldGenerator(9001UL), 32);
        _world.ReplicatedWorld.ChunkWorld = chunkWorld;
        chunkWorld.UpdateAroundPosition(Vector2.Zero, chunkRadius: 4, evictionRadius: 6);
        _archive.BindWorld(9001UL, "tester", "overworld");
        _archive.TakeLoadedMap(wait: true);
        _archive.RecordAroundPlayer(chunkWorld, null, Vector2.Zero, 0f, exploreRadiusChunks: 3);
        _ = _archive.Pins.Add(30f, 30f, MapPinIconKind.Home, "Camp");
        _ = _archive.Pins.Add(-20f, 12f, MapPinIconKind.Treasure, "Old chest");
        _archive.Way.RecordDeath(new Vector2(64f, 64f), chunkWorld.TileSize);
    }

    public void Dispose()
    {
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(24f)]
    [InlineData(72f)]
    [InlineData(4000f)]
    public void OpenWorldMap_UnchangedFrames_AllocateNothing(float radiusTiles)
    {
        _archive.Chunks.Count.Should().BeGreaterThan(0);
        WorldMapUiState state = new() { ShowLegend = true };
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        state.Camera.Place(Vector2.Zero);
        state.Camera.SetRadius(radiusTiles);
        using WorldMapModalWidget map = WorldMaps.Widget(_device, _world);
        MapLook look = new(2f, Still: false);

        AllocationResult result = AllocationProbe.Measure(iterations: 20, warmupIterations: 60, _ => map.Render(
            _sprites, _geometry, s_projection, _skin, _fonts, _archive.Chunks, _archive.Pins, _archive.Way, state, Width, Height,
            layout.MapViewport.Center, look: look));

        result.Bytes.Should().Be(0L, result.ToString());
    }

    [Fact]
    public void The_open_map_allocates_nothing_also_while_it_zooms()
    {
        ManualClock clock = new();
        WorldMapUiState state = new();
        state.Camera.Place(Vector2.Zero);
        using WorldMapModalWidget map = WorldMaps.Widget(_device, _world, clock);
        Vector2 cursor = WorldMapLayout.Compute(Width, Height).MapViewport.Center + new Vector2(90f, 40f);
        int frame = 0;

        AllocationResult result = AllocationProbe.Measure(iterations: 120, warmupIterations: 1200, iteration =>
        {
            frame++;
            if (frame % 12 == 0)
            {
                // A step in and a step out by turns, and the sheet unfolds anew.
                _ = map.HandleWheel(frame % 24 == 0 ? 1 : -1, cursor, state, _archive.Pins, _archive.Way, Width, Height);
                state.OpenedAt = null;
            }

            clock.Advance(TimeSpan.FromMilliseconds(16));
            map.Render(
                _sprites, _geometry, s_projection, _skin, _fonts, _archive.Chunks, _archive.Pins, _archive.Way, state, Width, Height,
                cursor, look: new MapLook(frame * 0.016f, Still: false));
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }

    [Theory]
    [InlineData(true, false, GraphicsQuality.High)]
    [InlineData(false, true, GraphicsQuality.High)]
    [InlineData(false, false, GraphicsQuality.Low)]
    public void On_a_still_map_the_view_is_there_at_once_and_nothing_unfolds(bool reduceMotion, bool reduceFlashes, GraphicsQuality quality)
    {
        DisplaySettings display = new() { ReduceMotion = reduceMotion, ReduceFlashes = reduceFlashes };
        MapLook look = new(2f, MapLook.IsStill(display, quality));
        ManualClock clock = new();
        WorldMapUiState state = new();
        state.Camera.Place(Vector2.Zero);
        using WorldMapModalWidget map = WorldMaps.Widget(_device, _world, clock);
        Vector2 cursor = WorldMapLayout.Compute(Width, Height).MapViewport.Center;
        map.Render(
            _sprites, _geometry, s_projection, _skin, _fonts, _archive.Chunks, _archive.Pins, _archive.Way, state, Width, Height,
            cursor, look: look);

        _ = map.HandleWheel(1, cursor, state, _archive.Pins, _archive.Way, Width, Height);

        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        state.Camera.View(in layout, clock.GetElapsedTime(0).TotalSeconds).RadiusTiles.Should().Be(state.Camera.Radius);
        MapUnfold.Open(0f, look.Still).Should().Be(1f);
    }

    [Fact]
    public void Open_AMovingMap_LiesOpenFromTheMiddleInTheFirstMoments()
    {
        MapUnfold.Open(0f, still: false).Should().Be(0f);
        MapUnfold.Open(MapUnfold.Seconds * 0.5f, still: false).Should().BeGreaterThan(0.5f).And.BeLessThan(1f);
        MapUnfold.Open(MapUnfold.Seconds, still: false).Should().Be(1f);
    }

    [Fact]
    public void Minimap_UnchangedFrames_AllocateNothing()
    {
        using MinimapRadarWidget minimap = new(_device);
        MapLook look = new(2f, Still: false);

        AllocationResult result = AllocationProbe.Measure(iterations: 20, warmupIterations: 60, _ =>
        {
            _sprites.Begin();
            minimap.DrawSkin(_sprites, _skin, _world, null, Width);
            _sprites.End();
            _geometry.Begin(s_projection);
            minimap.DrawGeometry(_geometry, _world, _world, _world.Pose, _world.Quests, 0UL, null, Width, _archive.Pins, _archive.Way, look);
            _geometry.End();
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }
}
