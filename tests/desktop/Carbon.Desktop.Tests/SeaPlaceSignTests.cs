// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the map shows of a wreck and a sunken temple (ADR-211 D7).</summary>
public sealed class SeaPlaceSignTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-sea-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(PlaceKind.Shipwreck, 17)]
    [InlineData(PlaceKind.SunkenTemple, 18)]
    public void SeaPlace_OnceSeen_IsMarkedOnceOnTheMap(PlaceKind kind, byte sign)
    {
        PlaceSites sites = s_generator.Places.First(places => places.Kind == kind);
        sites.TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();
        ExploredMap map = new(_directory);
        map.BindWorld(1337UL, "Aria");
        map.TakeLoadedMap(wait: true);
        map.Chunks.Landmarks.Should().NotContain(mark => mark.Type == (MapLandmarkKind)sign);

        ChunkWorld2D world = new(s_generator);
        Vector2 middle = new(site.TileX * Tile, site.TileY * Tile);
        world.UpdateAroundPosition(middle, chunkRadius: 2, evictionRadius: 4);
        _ = new GeneratedSiteStreamer(world).EnsureAround(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 2);
        map.RecordAroundPlayer(world, null, middle, 0f, exploreRadiusChunks: 1);

        map.Chunks.Landmarks.Where(mark => mark.Type == (MapLandmarkKind)sign).Should().ContainSingle();
    }
}
