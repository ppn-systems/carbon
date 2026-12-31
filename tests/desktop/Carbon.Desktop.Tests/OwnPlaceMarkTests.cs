// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World.Lifecycle;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The player's own waystones and bed on the World Map (ADR-152 D7).</summary>
[Collection("GameText")]
public sealed class OwnPlaceMarkTests : IDisposable
{
    private static readonly RectangleF s_viewport = new(0f, 0f, 640f, 360f);
    private static readonly WorldMapPlot s_plot = new(s_viewport, default, default);

    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
    private readonly ExploredMap _archive = new(string.Empty);

    public OwnPlaceMarkTests()
    {
        _world.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32);
        _archive.Chunks.Start(new ExploredMapData(), savedComing: false);
    }

    public void Dispose() => _world.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void TheBed_IsOnTheMap_OnlyAfterTheList_AndOnlyInItsWorld()
    {
        this.Marks(MapMarkKind.HomeBed).Should().Be(0, "no list has come");

        this.Tell(WaystoneDestinationKind.HomeBed, "elsewhere", 40, 0);
        this.Marks(MapMarkKind.HomeBed).Should().Be(0, "the bed is in another world");

        this.Tell(WaystoneDestinationKind.HomeBed, _world.WorldId, 40, 0);
        this.Marks(MapMarkKind.HomeBed).Should().Be(1);
    }

    [Fact]
    public void ABrokenWaystone_LeavesTheMap_WhenItsTileIsSeen()
    {
        this.Tell(WaystoneDestinationKind.Waystone, _world.WorldId, 40, 0);
        this.Marks(MapMarkKind.Waystone).Should().Be(1, "nobody has seen the tile since");

        _ = _world.ChunkWorld.Chunks.GetOrCreate(1, 0);
        this.Answer(1, 0);
        this.Marks(MapMarkKind.Waystone).Should().Be(0, "the server has told of the tile and no waystone stands on it");

        StructureTile stone = StructureTile.Empty with { Type = StructureKind.Waystone, Category = StructureCategory.Furniture };
        _world.ChunkWorld.Buildings.PlaceStructure(40, 0, in stone);
        this.Marks(MapMarkKind.Waystone).Should().Be(1);
    }

    [Fact]
    public void AChunkOnlyGenerated_ThreeChunksAway_KeepsItsMark()
    {
        // The client makes ground farther out than it asks the server about: what the seed makes holds no waystone.
        this.Tell(WaystoneDestinationKind.Waystone, _world.WorldId, 3 * 32, 0);
        _ = _world.ChunkWorld.Chunks.GetOrCreate(3, 0);

        this.Marks(MapMarkKind.Waystone, radiusTiles: 200f).Should().Be(1);

        this.Answer(3, 0);
        this.Marks(MapMarkKind.Waystone, radiusTiles: 200f).Should().Be(0);
    }

    // The server's answer for a chunk, as the session queues and applies it.
    private void Answer(int chunkX, int chunkY)
    {
        _world.ReplicatedWorld.Post(WorldInboxEvent.ForChunkAnswered(chunkX, chunkY));
        _world.ReplicatedWorld.Drain(_world.Parts.Scene.Inbox);
    }

    private void Tell(WaystoneDestinationKind kind, string worldId, int tileX, int tileY)
    {
        using ListWaystonesReply list = new()
        {
            Status = OpStatus.Ok,
            Destinations = [new WaystoneWire { Id = 1UL, Name = "Old Mill", Kind = kind, WorldId = worldId, TileX = tileX, TileY = tileY, Biome = (byte)BiomeKind.LushPlains }],
        };
        _world.Feature<TravelSession>().OnListWaystonesReply(list);
    }

    private int Marks(MapMarkKind kind, float radiusTiles = 60f)
    {
        MapMarkList list = new();
        WorldMapView view = new(0f, 0f, radiusTiles, s_viewport);
        MapSources from = new(_archive.Chunks, _archive.Pins, _archive.Way, new WorldMapUiState(), [], null);
        WorldMaps.Collector(_world).Collect(list, in from, in view, in s_plot);
        int found = 0;
        foreach (MapMark mark in list.Marks)
        {
            found += mark.Kind == kind ? 1 : 0;
        }

        return found;
    }
}
