// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>At far zoom a village's sign stands for the traders beside it (prompt 284 D6).</summary>
public sealed class WorldMapMarkCollectorTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly RectangleF s_viewport = new(0f, 0f, 640f, 360f);
    private static readonly WorldMapPlot s_plot = new(s_viewport, default, default);

    private readonly MultiplayerSession _world = new(new DesktopOptions());
    private readonly ExploredMap _archive = new(string.Empty);

    public WorldMapMarkCollectorTests()
    {
        _world.ReplicatedWorld.ChunkWorld = new ChunkWorld2D(new ProceduralWorldGenerator(9001UL), 32);
        ExploredMapData map = new();
        map.AddPoi(0, 0, MapLandmarkKind.RiverVillage);
        _archive.Chunks.Start(map, savedComing: false);
        this.Trader(1, 10f);
        this.Trader(2, 40f);
    }

    public void Dispose() => _world.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(200f, 1)] // 1.6 pixels a tile: only the trader 40 tiles out is drawn
    [InlineData(26f, 2)] // 6.9 pixels a tile: both are
    public void Collect_TradersByAVillage_AreDrawnOnlyWhenTheyHaveRoom(float radiusTiles, int traders)
    {
        WorldMapView view = new(0f, 0f, radiusTiles, s_viewport);
        MapMarkList list = new();

        new WorldMapMarkCollector().Collect(list, new MapSources(_world, _archive.Chunks, _archive.Pins, _archive.Way, new WorldMapUiState(), [], null), in view, in s_plot);

        int folk = 0;
        foreach (MapMark mark in list.Marks)
        {
            folk += mark.Rank == MapMarkRank.Folk ? 1 : 0;
        }

        folk.Should().Be(traders);
    }

    private void Trader(ulong id, float tileX)
    {
        using EntitySpawn spawn = new()
        {
            NetworkId = id,
            Kind = EntityKind.Npc,
            ArchetypeId = WorldActorCatalog.GeneralTrader,
            Name = "Trader",
            PositionX = tileX * Tile,
            PositionY = 0f,
            Radius = 8f,
            CurrentHealth = 10f,
            MaxHealth = 10f,
        };
        _world.Feature<RemoteEntitySession>().OnEntitySpawn(spawn);
    }
}
