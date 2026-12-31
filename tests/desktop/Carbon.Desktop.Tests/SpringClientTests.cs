// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Networking.Player;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows of a hot spring: its sign on the map and the count of a soak (ADR-213).</summary>
public sealed class SpringClientTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-spring-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Spring_OnceSeen_IsMarkedOnTheMapOnce()
    {
        s_generator.Places.Single(sites => sites.Kind == PlaceKind.HotSpring).TryFindNearest(0, 0, 4, out PlaceSite spring).Should().BeTrue();
        ExploredMap map = new(_directory);
        map.BindWorld(1337UL, "Aria");
        map.TakeLoadedMap(wait: true);
        map.Chunks.Landmarks.Should().NotContain(mark => mark.Type == MapLandmarkKind.HotSpring);

        ChunkWorld2D world = new(s_generator);
        Vector2 middle = new(spring.TileX * Tile, spring.TileY * Tile);
        world.UpdateAroundPosition(middle, chunkRadius: 2, evictionRadius: 4);
        _ = new GeneratedSiteStreamer(world)
            .EnsureAround(Chunk2D.ToChunkCoord(spring.TileX), Chunk2D.ToChunkCoord(spring.TileY), 2);
        map.RecordAroundPlayer(world, null, middle, 0f, exploreRadiusChunks: 1);

        map.Chunks.Landmarks.Where(mark => mark.Type == MapLandmarkKind.HotSpring).Should().ContainSingle();
    }

    [Fact]
    public void Needs_ToldOfTheSameSoakAgain_CountsItAnew()
    {
        HeroNeeds needs = new();
        using SoakChangedEvent started = new() { Milliseconds = 10_000U };
        using SoakChangedEvent ended = new() { Milliseconds = 0U };
        needs.Take(started);
        uint first = needs.SoakSerial;

        needs.Take(started);

        needs.SoakSerial.Should().NotBe(first, "the bar starts from nothing again");
        needs.Take(ended);
        needs.SoakMilliseconds.Should().Be(0U);
    }
}
