// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Minimap;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Hud.Minimap.WorldMap.Marks;
using Carbon.App.Hud.Minimap.WorldMap.Painters;
using Carbon.App.Networking.Session;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What each sign of the maps is and what is drawn for it: a sign added or changed shows here by name.</summary>
public sealed class MapSignRecordTests : IDisposable
{
    // Far from the town's balloon, so the only place on a map is the one under test.
    private const int Tile = 4000;

    private static readonly RectangleF s_viewport = new(0f, 0f, 640f, 360f);

    private readonly MultiplayerSession _session = new(new ServerOptions(), TestMachine.Paths());

    public void Dispose() => _session.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void EveryMinimapIconKind_IsDrawnAsRecorded()
    {
        using HeadlessGeometry geometry = new();
        RectangleF map = new(0f, 0f, 180f, 180f);
        MinimapIconPainter painter = new();
        List<string> drawn = [];
        foreach (MinimapIconKind kind in Enum.GetValues<MinimapIconKind>())
        {
            foreach (bool rim in new[] { false, true })
            {
                geometry.Clear();
                painter.Draw(geometry.Batch, [new MinimapIcon(kind, new Vector2(40f, 60f), IsRimHint: rim)], MapIconRank.Of(kind), null, in map, 0f);
                drawn.Add($"{kind}{(rim ? " rim" : "")}: {MapIconRank.Of(kind)} {Picture(geometry)}");
            }
        }

        drawn.Should().Equal(
            "Village: Village 11 59b6bc416e1585fd",
            "Village rim: Village 11 59b6bc416e1585fd",
            "Shrine: Village 204 d6edc5783dffd865",
            "Shrine rim: Village 204 d6edc5783dffd865",
            "Trader: Folk 11 59b6bc416e1585fd",
            "Trader rim: Folk 11 59b6bc416e1585fd",
            "Blacksmith: Folk 11 59b6bc416e1585fd",
            "Blacksmith rim: Folk 11 59b6bc416e1585fd",
            "Npc: Folk 9 dc432d1ab02455b5",
            "Npc rim: Folk 9 dc432d1ab02455b5",
            "Player: Folk 22 1f616250ecb71965",
            "Player rim: Folk 22 1f616250ecb71965",
            "Monster: Monster 18 b1ca99e038d70cec",
            "Monster rim: Monster 18 b1ca99e038d70cec",
            "MonsterElite: Monster 33 afa2a7f371870068",
            "MonsterElite rim: Monster 33 afa2a7f371870068",
            "MonsterBoss: Monster 45 d9824ee2eefffe16",
            "MonsterBoss rim: Monster 45 d9824ee2eefffe16",
            "CaveEntrance: Village 276 4202a0473db1fbc5",
            "CaveEntrance rim: Village 276 4202a0473db1fbc5",
            "CaveExit: Village 368 e5735f5637170635",
            "CaveExit rim: Village 12 8c41799b02571c3d",
            "WanderingTrader: Folk 72 3ce414c49ede05b9",
            "WanderingTrader rim: Folk 72 3ce414c49ede05b9",
            "Airship: Village 156 16a5847e9378d101",
            "Airship rim: Village 156 16a5847e9378d101",
            "Motherlode: Village 196 206397671c7f0f81",
            "Motherlode rim: Village 196 206397671c7f0f81",
            "OutpostHeld: Village 164 5109fd132c321549",
            "OutpostHeld rim: Village 164 5109fd132c321549",
            "OutpostFreed: Village 196 8cfd3080655c23e9",
            "OutpostFreed rim: Village 196 8cfd3080655c23e9",
            "Inn: Village 180 79ce4f1e10424a21",
            "Inn rim: Village 180 79ce4f1e10424a21",
            "Lighthouse: Village 120 ca3ca149fa1bfe11",
            "Lighthouse rim: Village 120 ca3ca149fa1bfe11",
            "HotSpring: Village 152 54185b98ea28fd29",
            "HotSpring rim: Village 152 54185b98ea28fd29",
            "Shipwreck: Village 196 3214364c7b3e9cd5",
            "Shipwreck rim: Village 196 3214364c7b3e9cd5",
            "SunkenTemple: Village 244 2a8869bf3b9cfc11",
            "SunkenTemple rim: Village 244 2a8869bf3b9cfc11",
            "DeepShaft: Village 220 fbb0fdb6e1268e21",
            "DeepShaft rim: Village 220 fbb0fdb6e1268e21",
            "DeepAscent: Village 180 74a30df6256cf5b9",
            "DeepAscent rim: Village 12 8c41799b02571c3d",
            "LeftHome: Village 140 675afa9f08559605",
            "LeftHome rim: Village 140 675afa9f08559605",
            "MinersCamp: Village 140 234156ebc9b7bef5",
            "MinersCamp rim: Village 140 234156ebc9b7bef5",
            "RootTemple: Village 136 43b2e5780da9eaf5",
            "RootTemple rim: Village 136 43b2e5780da9eaf5",
            "GreatTemple: Village 220 e1f0cca5e3501ba1",
            "GreatTemple rim: Village 220 e1f0cca5e3501ba1",
            "KeeperLair: Village 136 742beeac2660d86d",
            "KeeperLair rim: Village 136 742beeac2660d86d");
    }

    [Fact]
    public void EveryMapMarkKind_IsDrawnAsRecorded()
    {
        using HeadlessGeometry geometry = new();
        List<string> drawn = [];
        foreach (MapMarkKind kind in Enum.GetValues<MapMarkKind>())
        {
            foreach (byte variant in VariantsOf(kind))
            {
                geometry.Clear();
                MapMark mark = new(kind, MapMarkRank.Village, new Vector2(40f, 60f), Vector2.Zero) { Variant = variant, Direction = Vector2.UnitX, Tint = new ColorRgba(1, 2, 3, 255) };
                MapLook look = new(0f, Still: true);
                WorldMapMarkPainter.Draw(geometry.Batch, [mark], in look, 10f);
                drawn.Add($"{kind} {variant}: {Picture(geometry)}");
            }
        }

        drawn.Should().Equal(
            "Actor 2: 46 1112ec2104d07bcd",
            "Actor 3: 12 9bd6b2d36c13706d",
            "Actor 4: 9 da3bd4aa97bf62ed",
            "Actor 5: 22 d1904455a58c75f9",
            "Actor 6: 18 67a7122e3b13613c",
            "Actor 7: 33 7bef3d1923299100",
            "Actor 8: 45 2b2f5b77f0ffb212",
            "Actor 11: 72 38ced5c7b5dd65d9",
            "Pin 0: 41 cd8d42f1563a929f",
            "Death 0: 16 aa17876adf619d25",
            "Village 1: 252 998a307b05cb3ff5",
            "Village 5: 280 4769534d58865485",
            "Village 6: 176 58bd07e6ed2ea1f9",
            "Village 7: 232 022d280ab35ec2d1",
            "Shrine 3: 204 308217bad387196d",
            "CaveEntrance 8: 276 ef10d8f269ce7ddd",
            "CaveExit 9: 368 417bb61a12599515",
            "Airship 0: 156 558e68ef97ce04f1",
            "Airship 10: 156 558e68ef97ce04f1",
            "Motherlode 11: 196 18f11d72e1e3d8d1",
            "OutpostHeld 12: 164 b8ca5213e2816841",
            "OutpostFreed 13: 196 2680fd9ba76cb911",
            "Inn 14: 180 93acee7a76eb60c9",
            "Lighthouse 15: 120 4221cd0e480f56e1",
            "HotSpring 16: 152 491a0d74b7a2b531",
            "Shipwreck 17: 196 203a8a5900df9f7d",
            "SunkenTemple 18: 244 4d782cd9b9374e89",
            "KeeperLair 25: 136 393f52a7fe1ab3e5",
            "Party 0: 92 701582988a298fd5",
            "Boss 0: 176 f2df957e1f33e7c5",
            "Quest 0: 21 855087eea81e573e",
            "Ping 0: 73 3d0ddef082dd431d",
            "Hero 0: 352 2348059895d02c91",
            "HeroRim 0: 12 8d9302728a332ce3",
            "Rim 0: 12 12100ab745a27615",
            "Label 0: 0 cbf29ce484222325",
            "Waystone 0: 148 c4d8c3cfae856f49",
            "HomeBed 0: 160 d153534750b25065",
            "DeepShaft 19: 220 7f1e384b684eada9",
            "DeepAscent 20: 180 df2e95f1feeef921",
            "LeftHome 21: 140 66b7223c066067dd",
            "MinersCamp 22: 140 6457b9f7b2306a0d",
            "RootTemple 23: 136 c02004659d4ac135",
            "GreatTemple 24: 220 3ee4714121fc99d9");
    }

    [Fact]
    public void Legend_GlyphsAreDrawnAsRecorded()
    {
        using HeadlessGeometry geometry = new();
        WorldMapLayout layout = WorldMapLayout.Compute(1280, 720);

        WorldMapLegend.DrawGlyphs(geometry.Batch, in layout);

        Picture(geometry).Should().Be("4461 2d2ea9d9c1766eec");
        WorldMapLayout.LegendRowCount.Should().Be(31);
    }

    [Fact]
    public void EveryMapLandmarkKind_GoesToBothMapsAsRecorded()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(9001UL), 32);
        _session.ReplicatedWorld.ChunkWorld = world;
        List<string> said = [];
        foreach (MapLandmarkKind kind in Enum.GetValues<MapLandmarkKind>())
        {
            if (kind == MapLandmarkKind.None)
            {
                said.Add($"{kind}: lasting {kind.IsLasting()}");
                continue;
            }

            said.Add($"{kind}: lasting {kind.IsLasting()}, {WorldMapLandmarkNames.Key(kind)}, minimap {MinimapSign(world, kind)}, map {WorldMapSign(_session, kind)}");
        }

        said.Should().Equal(
            "None: lasting False",
            "RiverVillage: lasting True, village_land.river, minimap none, map Village 16x11",
            "MountainShrine: lasting True, world_map.landmark_shrine, minimap none, map Shrine 12x12",
            "DesertVillage: lasting True, village_land.desert, minimap none, map Village 16x11",
            "SnowVillage: lasting True, village_land.snow, minimap none, map Village 14x12",
            "SwampVillage: lasting True, village_land.swamp, minimap none, map Village 16x12",
            "CaveEntrance: lasting True, world_map.landmark_cave_entrance, minimap none, map CaveEntrance 16x11",
            "CaveExit: lasting True, world_map.landmark_cave_exit, minimap none, map CaveExit 14x12",
            "Balloon: lasting True, world_map.landmark_balloon, minimap Airship Village, map Airship 10x12",
            "Motherlode: lasting True, world_map.landmark_motherlode, minimap Motherlode Village, map Motherlode 12x10",
            "OutpostHeld: lasting True, world_map.landmark_outpost_held, minimap OutpostHeld Village, map OutpostHeld 12x10",
            "OutpostFreed: lasting True, world_map.landmark_outpost_freed, minimap OutpostFreed Village, map OutpostFreed 12x10",
            "Inn: lasting True, world_map.landmark_inn, minimap Inn Village, map Inn 14x10",
            "Lighthouse: lasting True, world_map.landmark_lighthouse, minimap Lighthouse Village, map Lighthouse 14x11",
            "HotSpring: lasting True, world_map.landmark_hotspring, minimap HotSpring Village, map HotSpring 14x9",
            "Shipwreck: lasting True, world_map.landmark_shipwreck, minimap Shipwreck Village, map Shipwreck 14x11",
            "SunkenTemple: lasting True, world_map.landmark_sunken_temple, minimap SunkenTemple Village, map SunkenTemple 14x11",
            "DeepShaft: lasting True, world_map.landmark_deep_shaft, minimap DeepShaft Village, map DeepShaft 14x11",
            "DeepAscent: lasting True, world_map.landmark_deep_ascent, minimap DeepAscent Village, map DeepAscent 14x12",
            "LeftHome: lasting True, world_map.landmark_left_home, minimap LeftHome Village, map LeftHome 16x9",
            "MinersCamp: lasting True, world_map.landmark_miners_camp, minimap MinersCamp Village, map MinersCamp 14x10",
            "RootTemple: lasting True, world_map.landmark_root_temple, minimap RootTemple Village, map RootTemple 14x10",
            "GreatTemple: lasting True, world_map.landmark_great_temple, minimap GreatTemple Village, map GreatTemple 14x11",
            "KeeperLair: lasting True, world_map.landmark_keeper_lair, minimap KeeperLair Village, map KeeperLair 12x10");
    }

    [Fact]
    public void EveryPlaceKind_HasItsMark()
    {
        foreach (PlaceKind kind in Enum.GetValues<PlaceKind>())
        {
            MapLandmarkMapper.FromPlace(kind).ToString().Should().Be(kind.ToString());
        }
    }

    [Fact]
    public void EveryPointOfInterestKind_ComesBackFromItsMark()
    {
        foreach (PointOfInterestKind kind in Enum.GetValues<PointOfInterestKind>())
        {
            MapLandmarkMapper.ToPointOfInterest(MapLandmarkMapper.FromPointOfInterest(kind)).Should().Be(kind);
        }
    }

    // A place's mark carries its landmark kind, which is what tells the villages apart.
    private static byte[] VariantsOf(MapMarkKind kind) => kind switch
    {
        MapMarkKind.Actor =>
        [
            (byte)MinimapIconKind.Trader, (byte)MinimapIconKind.Blacksmith, (byte)MinimapIconKind.Npc, (byte)MinimapIconKind.Player,
            (byte)MinimapIconKind.Monster, (byte)MinimapIconKind.MonsterElite, (byte)MinimapIconKind.MonsterBoss, (byte)MinimapIconKind.WanderingTrader,
        ],
        MapMarkKind.Village => [(byte)MapLandmarkKind.RiverVillage, (byte)MapLandmarkKind.DesertVillage, (byte)MapLandmarkKind.SnowVillage, (byte)MapLandmarkKind.SwampVillage],
        MapMarkKind.Shrine => [(byte)MapLandmarkKind.MountainShrine],
        MapMarkKind.KeeperLair => [(byte)MapLandmarkKind.KeeperLair],
        MapMarkKind.CaveEntrance => [(byte)MapLandmarkKind.CaveEntrance],
        MapMarkKind.CaveExit => [(byte)MapLandmarkKind.CaveExit],
        MapMarkKind.DeepShaft => [(byte)MapLandmarkKind.DeepShaft],
        MapMarkKind.DeepAscent => [(byte)MapLandmarkKind.DeepAscent],

        // The town's balloon is gathered with no variant, a balloon seen in the country with one.
        MapMarkKind.Airship => [0, (byte)MapLandmarkKind.Balloon],
        MapMarkKind.Motherlode => [(byte)MapLandmarkKind.Motherlode],
        MapMarkKind.OutpostHeld => [(byte)MapLandmarkKind.OutpostHeld],
        MapMarkKind.OutpostFreed => [(byte)MapLandmarkKind.OutpostFreed],
        MapMarkKind.Inn => [(byte)MapLandmarkKind.Inn],
        MapMarkKind.Lighthouse => [(byte)MapLandmarkKind.Lighthouse],
        MapMarkKind.HotSpring => [(byte)MapLandmarkKind.HotSpring],
        MapMarkKind.Shipwreck => [(byte)MapLandmarkKind.Shipwreck],
        MapMarkKind.SunkenTemple => [(byte)MapLandmarkKind.SunkenTemple],
        MapMarkKind.LeftHome => [(byte)MapLandmarkKind.LeftHome],
        MapMarkKind.MinersCamp => [(byte)MapLandmarkKind.MinersCamp],
        MapMarkKind.RootTemple => [(byte)MapLandmarkKind.RootTemple],
        MapMarkKind.GreatTemple => [(byte)MapLandmarkKind.GreatTemple],
        MapMarkKind.Pin or MapMarkKind.Death or MapMarkKind.Party or MapMarkKind.Boss or MapMarkKind.Quest or MapMarkKind.Ping or
            MapMarkKind.Hero or MapMarkKind.HeroRim or MapMarkKind.Rim or MapMarkKind.Label or MapMarkKind.Waystone or
            MapMarkKind.HomeBed or _ => [0],
    };

    private static string Picture(HeadlessGeometry geometry)
    {
        ulong hash = 14695981039346656037UL;
        foreach (VertexColor vertex in geometry.Vertices)
        {
            Mix((long)MathF.Round(vertex.Position.X * 100f));
            Mix((long)MathF.Round(vertex.Position.Y * 100f));
            Mix(vertex.Color);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{geometry.VertexCount} {hash:x16}");

        void Mix(long value) => hash = (hash ^ (ulong)value) * 1099511628211UL;
    }

    private static string MinimapSign(ChunkWorld2D world, MapLandmarkKind kind)
    {
        MinimapView view = new(Tile, Tile, 30f, new RectangleF(1000f, 100f, 180f, 180f));
        Span<MinimapIcon> icons = stackalloc MinimapIcon[4];
        int count = MinimapIconCollector.Collect(world, [], new NoNpcs(), 0UL, in view, 32f, icons, seen: [new MapLandmark(Tile, Tile, kind)]);
        count.Should().BeLessThan(2);
        return count == 0 ? "none" : $"{icons[0].Kind} {MapIconRank.Of(icons[0].Kind)}";
    }

    private static string WorldMapSign(MultiplayerSession session, MapLandmarkKind kind)
    {
        ExploredMap archive = new(string.Empty);
        ExploredMapData data = new();
        data.AddPoi(Tile, Tile, kind);
        archive.Chunks.Start(data, savedComing: false);
        WorldMapView view = new(Tile, Tile, 26f, s_viewport);
        WorldMapPlot plot = new(s_viewport, default, default);
        MapMarkList list = new();
        WorldMaps.Collector(session).Collect(list, new MapSources(archive.Chunks, archive.Pins, archive.Way, new WorldMapUiState(), [], null), in view, in plot);
        foreach (MapMark mark in list.Marks)
        {
            if (mark.Rank == MapMarkRank.Village)
            {
                mark.Variant.Should().Be((byte)kind);
                return string.Create(CultureInfo.InvariantCulture, $"{mark.Kind} {mark.Half.X}x{mark.Half.Y}");
            }
        }

        return "none";
    }

    private sealed class NoNpcs : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;
    }
}
