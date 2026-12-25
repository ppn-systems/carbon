// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Data;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What moves on a map and what holds it still (prompt 284 D2 and D5).</summary>
public sealed class MapMotionTests : IDisposable
{
    private static readonly RectangleF s_plot = new(0f, 0f, 640f, 360f);
    private static readonly WorldMapView s_view = new(0f, 0f, 72f, s_plot);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin;

    public MapMotionTests()
    {
        _sprites = new SpriteBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
    }

    public void Dispose()
    {
        _skin.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(true, false, GraphicsQuality.High)]
    [InlineData(false, true, GraphicsQuality.High)]
    [InlineData(false, false, GraphicsQuality.Low)]
    public void StillMap_HeroAndCloudsAreTheSameAtTwoTimes(bool reduceMotion, bool reduceFlashes, GraphicsQuality quality)
    {
        UiSettings settings = new() { ReduceMotion = reduceMotion, ReduceFlashes = reduceFlashes, EffectiveGraphicsQuality = quality };
        bool still = MapLook.IsStill(settings);
        still.Should().BeTrue();
        MapLook early = new(0.3f, still);
        MapLook late = new(9.1f, still);

        this.Hero(late, sinceOpened: 5f).Should().Equal(this.Hero(early, sinceOpened: 0.1f));
        this.Clouds(late.Motion).Should().Equal(this.Clouds(early.Motion));
    }

    [Fact]
    public void MovingMap_RingPulsesAndCloudsDrift()
    {
        MapLook early = new(0.3f, Still: false);
        MapLook late = new(9.1f, Still: false);

        this.Hero(late, sinceOpened: 5f).Should().NotEqual(this.Hero(early, sinceOpened: 5f));
        this.Clouds(late.Motion).Should().NotEqual(this.Clouds(early.Motion));
    }

    [Fact]
    public void OpenedMap_ARingClosesOnTheHero_ForTheFirstMomentsOnly()
    {
        MapLook look = new(2f, Still: false);

        this.Hero(look, sinceOpened: 0.1f).Count.Should().BeGreaterThan(this.Hero(look, sinceOpened: 1f).Count);
    }

    [Fact]
    public void LandWithEveryNeighbourExplored_HasNoCloudsQueuedUnderIt()
    {
        ExploredMapData map = new();
        for (int cy = -9; cy <= 9; cy++)
        {
            for (int cx = -9; cx <= 9; cx++)
            {
                map.Chunks[Chunk2D.PackKey(cx, cy)] = new ExploredChunkSnapshot(cx, cy, new byte[ExploredChunkSnapshot.PixelByteCount], new byte[ExploredChunkSnapshot.BiomeByteCount]);
            }
        }

        ExploredChunks chunks = new ExploredMap(string.Empty).Chunks;
        chunks.Start(map, savedComing: false);

        _sprites.Begin();
        FogClouds.Draw(_sprites, _skin, in s_view, in s_plot, 0d, chunks);
        byte[] queued = BatchContents.SpriteVertexBytes(_sprites);
        _sprites.End();

        queued.Should().BeEmpty();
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

    private byte[] Clouds(float seconds)
    {
        _sprites.Begin();
        FogClouds.Draw(_sprites, _skin, in s_view, in s_plot, seconds);
        byte[] queued = BatchContents.SpriteVertexBytes(_sprites);
        _sprites.End();
        queued.Should().NotBeEmpty();
        return queued;
    }
}
