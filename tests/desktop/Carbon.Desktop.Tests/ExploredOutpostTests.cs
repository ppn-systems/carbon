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
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the explored map shows of an outpost (ADR-205 D12).</summary>
public sealed class ExploredOutpostTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-outpost-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Outpost_ShowsHeldOnceSeen_ThenFreed_AndNeverHeldAgain()
    {
        OutpostSite site = Enumerable.Range(0, 400)
            .Select(cell => s_generator.Outposts.GetCell(cell % 20, cell / 20))
            .First(candidate => candidate.Exists);
        ExploredMap map = new(_directory);
        map.BindWorld(1337UL, "Aria");
        map.TakeLoadedMap(wait: true);
        ChunkWorld2D world = new(s_generator);

        Record(map, world, site);
        Signs(map).Should().Equal(MapLandmarkKind.OutpostHeld);

        ChunkWorld2D fallen = new(s_generator);
        Stand(fallen, site);
        OutpostRuin.Release(fallen, in site);
        map.Chunks.Invalidate(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY));
        Record(map, fallen, site);
        Signs(map).Should().Equal(MapLandmarkKind.OutpostFreed);

        map.Chunks.Invalidate(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY));
        Record(map, new ChunkWorld2D(s_generator), site);
        Signs(map).Should().Equal(MapLandmarkKind.OutpostFreed);
    }

    private static Vector2 Middle(OutpostSite site) => new(site.TileX * Tile, site.TileY * Tile);

    private static void Record(ExploredMap map, ChunkWorld2D world, OutpostSite site)
    {
        Stand(world, site);
        map.RecordAroundPlayer(world, null, Middle(site), 0f, exploreRadiusChunks: 1);
    }

    private static void Stand(ChunkWorld2D world, OutpostSite site)
    {
        world.UpdateAroundPosition(Middle(site), chunkRadius: 2, evictionRadius: 4);
        _ = new GeneratedSiteStreamer(world).EnsureAround(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY), 2);
    }

    private static MapLandmarkKind[] Signs(ExploredMap map) => [.. map.Chunks.Landmarks
        .Where(mark => mark.Type is MapLandmarkKind.OutpostHeld or MapLandmarkKind.OutpostFreed)
        .Select(mark => mark.Type)];
}
