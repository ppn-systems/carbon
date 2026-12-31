// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>At far zoom a village's sign stands for the traders beside it (prompt 284 D6).</summary>
public sealed class WorldMapMarkCollectorTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly RectangleF s_viewport = new(0f, 0f, 640f, 360f);
    private static readonly WorldMapPlot s_plot = new(s_viewport, default, default);

    private readonly MultiplayerSession _world = new(new ServerOptions(), new PathOptions());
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

        WorldMaps.Collector(_world).Collect(list, this.Sources(), in view, in s_plot);

        Folk(list).Should().Be(traders);
    }

    [Fact]
    public void Collect_APlayerAndAMonster_ThePlayerLiesOnTop()
    {
        this.Spawn(3, EntityKind.Monster, 0, 6f);
        this.Spawn(4, EntityKind.Player, 0, 6f);
        WorldMapView view = new(0f, 0f, 26f, s_viewport);
        MapMarkList list = new();

        WorldMaps.Collector(_world).Collect(list, this.Sources(), in view, in s_plot);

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

        WorldMaps.Collector(_world).Collect(list, this.Sources(), in view, in s_plot);

        Folk(list).Should().Be(2);
    }

    [Fact]
    public void A_village_is_named_before_a_cave()
    {
        // Both names want the room under the signs, and the cave was told after the village: the village still has it.
        _archive.Chunks.Start(Places((MapLandmarkKind.RiverVillage, 0, 0), (MapLandmarkKind.CaveEntrance, 8, 0)), savedComing: false);
        WorldMapView view = new(0f, 0f, 26f, s_viewport);
        MapMarkList list = new();
        WorldMaps.Collector(_world).Collect(list, this.Sources(), in view, in s_plot);
        Vector2[] sizes = new Vector2[list.Marks.Length];
        Array.Fill(sizes, new Vector2(72f, 13f));
        RectangleF[] places = new RectangleF[list.Marks.Length];

        MapNamePlacer.Place(list.Marks, sizes, in s_plot, places);

        int village = IndexOf(list, MapMarkKind.Village);
        places[village].Y.Should().BeGreaterThan(list.Marks[village].Box.Bottom, "the first choice is under the sign");
    }

    [Theory]
    [InlineData(200f, true, false)] // 0.9 pixels a tile
    [InlineData(26f, true, true)] // 6.9 pixels a tile
    [InlineData(700f, false, false)] // 0.26 pixels a tile
    public void Collect_ACaveIsNamedLaterThanAVillage(float radiusTiles, bool village, bool cave)
    {
        _archive.Chunks.Start(Places((MapLandmarkKind.RiverVillage, 0, 0), (MapLandmarkKind.CaveEntrance, 4, 0)), savedComing: false);
        WorldMapView view = new(0f, 0f, radiusTiles, s_viewport);
        MapMarkList list = new();

        WorldMaps.Collector(_world).Collect(list, this.Sources(), in view, in s_plot);

        (list.Marks[IndexOf(list, MapMarkKind.Village)].Name is not null).Should().Be(village);
        (list.Marks[IndexOf(list, MapMarkKind.CaveEntrance)].Name is not null).Should().Be(cave);
    }

    [Fact]
    public void A_friend_off_the_map_has_an_arrow_and_another_pin_has_none()
    {
        _archive.Chunks.Start(new ExploredMapData(), savedComing: false);
        _archive.Pins.Add(0f, 2000f, MapPinIconKind.Home, "Home", activateNavigation: false);
        PartyView party = new([Member("Me", 0), Member("Friend", 2000)], 0, 0);
        WorldMapView view = new(0f, 0f, 26f, s_viewport);
        MapMarkList list = new();

        WorldMaps.Collector(_world).Collect(list, this.Sources() with { Party = party }, in view, in s_plot);

        List<MapMark> arrows = Arrows(list);
        arrows.Should().ContainSingle("the friend is looked for, a pin nobody is led to is not");
        arrows[0].Name.Should().Be("Friend");
        arrows[0].Direction.X.Should().BeGreaterThan(0f);
        s_plot.Contains(arrows[0].Position, 4f).Should().BeTrue();
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Collect_AGuidedPinOffTheMap_HasAnArrowUnlessPinsAreHidden(bool showPins, int arrows)
    {
        _archive.Chunks.Start(new ExploredMapData(), savedComing: false);
        _archive.Pins.Add(2000f, 0f, MapPinIconKind.Home, "Home");
        WorldMapView view = new(0f, 0f, 26f, s_viewport);
        MapMarkList list = new();
        MapSources from = this.Sources();
        from.State.ShowPins = showPins;

        WorldMaps.Collector(_world).Collect(list, in from, in view, in s_plot);

        Arrows(list).Should().HaveCount(arrows);
    }

    private static PartyMemberView Member(string name, int tileX) => new(name, true, X: (int)(tileX * Tile), WorldId: "overworld");

    private static List<MapMark> Arrows(MapMarkList list)
    {
        List<MapMark> arrows = [];
        foreach (MapMark mark in list.Marks)
        {
            if (mark.Kind == MapMarkKind.Rim)
            {
                arrows.Add(mark);
            }
        }

        return arrows;
    }

    private static ExploredMapData Places(params (MapLandmarkKind Kind, int X, int Y)[] places)
    {
        ExploredMapData map = new();
        foreach ((MapLandmarkKind kind, int x, int y) in places)
        {
            map.AddPoi(x, y, kind);
        }

        return map;
    }

    private static int IndexOf(MapMarkList list, MapMarkKind kind)
    {
        for (int i = 0; i < list.Marks.Length; i++)
        {
            if (list.Marks[i].Kind == kind)
            {
                return i;
            }
        }

        return -1;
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

    private MapSources Sources() => new(_archive.Chunks, _archive.Pins, _archive.Way, new WorldMapUiState(), [], null);

    private void Trader(ulong id, float tileX) => this.Spawn(id, EntityKind.Npc, WorldActorCatalog.GeneralTrader, tileX);

    private void Spawn(ulong id, EntityKind kind, ushort archetype, float tileX)
    {
        using EntityEnteredViewEvent spawn = new()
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
        _world.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
    }
}
