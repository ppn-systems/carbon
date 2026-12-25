// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
    [InlineData(200f, 1)] // 0.9 pixels a tile: only the trader 40 tiles out is drawn
    [InlineData(26f, 2)] // 6.9 pixels a tile: both are
    public void Collect_TradersByAVillage_AreDrawnOnlyWhenTheyHaveRoom(float radiusTiles, int traders)
    {
        WorldMapView view = new(0f, 0f, radiusTiles, s_viewport);
        MapMarkList list = new();

        new WorldMapMarkCollector().Collect(list, this.Sources(), in view, in s_plot);

        Folk(list).Should().Be(traders);
    }

    [Fact]
    public void Collect_APlayerAndAMonster_ThePlayerLiesOnTop()
    {
        this.Spawn(3, EntityKind.Monster, 0, 6f);
        this.Spawn(4, EntityKind.Player, 0, 6f);
        WorldMapView view = new(0f, 0f, 26f, s_viewport);
        MapMarkList list = new();

        new WorldMapMarkCollector().Collect(list, this.Sources(), in view, in s_plot);

        List<MinimapIconKind> kinds = [];
        foreach (MapMark mark in list.Marks)
        {
            if (mark.Kind == MapMarkKind.Actor)
            {
                kinds.Add((MinimapIconKind)mark.Variant);
            }
        }

        kinds.IndexOf(MinimapIconKind.Player).Should().BeGreaterThan(kinds.IndexOf(MinimapIconKind.Monster), "a later mark is drawn over an earlier one");
    }

    [Fact]
    public void Collect_TheVillageSignIsOutsideThePlot_ItStandsForNoTrader()
    {
        // 0.9 pixels a tile with the village just beyond the left edge: both traders are still on the plot.
        WorldMapView view = new(350f, 0f, 200f, s_viewport);
        MapMarkList list = new();

        new WorldMapMarkCollector().Collect(list, this.Sources(), in view, in s_plot);

        Folk(list).Should().Be(2);
    }

    private static int Folk(MapMarkList list)
    {
        int folk = 0;
        foreach (MapMark mark in list.Marks)
        {
            folk += mark.Rank == MapMarkRank.Folk ? 1 : 0;
        }

        return folk;
    }

    private MapSources Sources() => new(_world, _archive.Chunks, _archive.Pins, _archive.Way, new WorldMapUiState(), [], null);

    private void Trader(ulong id, float tileX) => this.Spawn(id, EntityKind.Npc, WorldActorCatalog.GeneralTrader, tileX);

    private void Spawn(ulong id, EntityKind kind, ushort archetype, float tileX)
    {
        using EntitySpawn spawn = new()
        {
            NetworkId = id,
            Kind = kind,
            ArchetypeId = archetype,
            Name = "Actor",
            PositionX = tileX * Tile,
            PositionY = 0f,
            Radius = 8f,
            CurrentHealth = 10f,
            MaxHealth = 10f,
        };
        _world.Feature<RemoteEntitySession>().OnEntitySpawn(spawn);
    }
}
