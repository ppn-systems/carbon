// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows of a lighthouse: its sign on the map, its turning light and its angler (ADR-210).</summary>
public sealed class LighthouseSignTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-lighthouse-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Lighthouse_OnceSeen_IsMarkedOnceOnTheMapAtItsPier()
    {
        s_generator.Places[1].TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();
        ExploredMap map = new(_directory);
        map.BindWorld(1337UL, "Aria");
        map.TakeLoadedMap(wait: true);
        map.Chunks.Landmarks.Should().NotContain(mark => mark.Type == MapLandmarkKind.Lighthouse);

        ChunkWorld2D world = new(s_generator);
        Vector2 middle = new(site.TileX * Tile, site.TileY * Tile);
        world.UpdateAroundPosition(middle, chunkRadius: 2, evictionRadius: 4);
        _ = new GeneratedSiteStreamer(world).EnsureAround(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 2);
        map.RecordAroundPlayer(world, null, middle, 0f, exploreRadiusChunks: 1);

        map.Chunks.Landmarks.Where(mark => mark.Type == MapLandmarkKind.Lighthouse).Should().ContainSingle();
    }

    [Fact]
    public void Beam_ShinesAtNightAndInHardRain_NotByAClearDay()
    {
        LighthouseRenderer.Strength(night: 0f, rain: 0f).Should().Be(0f);
        LighthouseRenderer.Strength(night: 1f, rain: 0f).Should().Be(1f);
        LighthouseRenderer.Strength(night: 0f, rain: 0.8f).Should().Be(1f);
    }

    [Fact]
    public void Beam_TurnsSlowerWithReduceFlashes_AndHoldsWithReduceMotion()
    {
        float full = LighthouseRenderer.AngleAt(2f, reduceFlashes: false, reduceMotion: false);
        float steady = LighthouseRenderer.AngleAt(2f, reduceFlashes: true, reduceMotion: false);

        full.Should().BeGreaterThan(steady).And.BeGreaterThan(0f);
        steady.Should().BeGreaterThan(0f);
        LighthouseRenderer.AngleAt(2f, reduceFlashes: false, reduceMotion: true)
            .Should().Be(LighthouseRenderer.AngleAt(9f, reduceFlashes: false, reduceMotion: true));
    }

    [Fact]
    public void Counter_OfTheAngler_TradesBothWaysAndDoesNotRepair()
    {
        TraderView angler = TraderViews.Of(1UL, TraderKind.Angler, 1L, DateTimeOffset.UnixEpoch, [], [], [], [], [], canRepair: false);

        TradeWindowRules.BuysFromPlayers(angler).Should().BeTrue();
        TradeWindowRules.ShowsRepair(angler).Should().BeFalse();
    }
}
