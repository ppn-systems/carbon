// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows of an inn: its sign on the map, its board and its keeper's counter (ADR-212).</summary>
[Collection("GameText")]
public sealed class InnMapAndBoardTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly ProceduralWorldGenerator s_generator = new(1337UL);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "carbon-inn-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Inn_OnceSeen_IsMarkedOnTheMapWhereItStands()
    {
        PlaceSite inn = Inn();
        ExploredMap map = this.Map();
        map.Chunks.Landmarks.Should().NotContain(mark => mark.Type == MapLandmarkKind.Inn);

        See(map, inn.TileX, inn.TileY);

        map.Chunks.Landmarks.Where(mark => mark.Type == MapLandmarkKind.Inn)
            .Select(mark => (mark.TileX, mark.TileY)).Should().Equal((inn.TileX, inn.TileY));
    }

    [Fact]
    public void Board_NamesItsVillageOnlyOnceThePlayerHasSeenIt_AndMarksNothing()
    {
        PlaceSite inn = Inn();
        BoardReading reading = BoardReading.At(s_generator, inn.TileX, inn.TileY);
        ExploredMap map = this.Map();
        InnBoardWidget board = new(new KnownVillages(map));

        board.Word(reading, (inn.TileX, inn.TileY));

        board.Says(0).Title.Should().Be(GameText.Get("inn_board.village"));
        board.Says(0).Way.Should().Contain(reading.Village.Tiles(inn.TileX, inn.TileY).ToString(System.Globalization.CultureInfo.CurrentCulture));
        board.Says(1).Title.Should().Be(GameText.Get("inn_board.cave"));
        map.Chunks.Landmarks.Should().BeEmpty("reading a board puts nothing on the map");

        See(map, reading.Village.TileX, reading.Village.TileY);
        board.Word(reading, (inn.TileX, inn.TileY));

        board.Says(0).Title.Should().Be(VillageNames.Of(1337UL, reading.Village.Village, reading.Village.TileX, reading.Village.TileY));
    }

    [Fact]
    public void Board_WithNothingInReach_SaysSoAndGivesNoWay()
    {
        InnBoardWidget board = new(villages: null);

        board.Word(default(BoardReading), (0, 0));

        board.Says(0).Should().Be((GameText.Get("inn_board.no_village"), string.Empty));
        board.Says(1).Should().Be((GameText.Get("inn_board.no_cave"), string.Empty));
    }

    [Fact]
    public void Board_BeforeItIsRead_SaysItIsBeingRead()
    {
        InnBoardWidget board = new(villages: null);

        board.Word(reading: null, (0, 0));

        board.Says(0).Should().Be((GameText.Get("inn_board.reading"), string.Empty));
    }

    [Fact]
    public void Counter_OfAnInnkeeper_TradesBothWaysAndDoesNotRepair()
    {
        TraderView keeper = TraderViews.Of(1UL, TraderKind.Innkeeper, 1L, DateTimeOffset.UnixEpoch, [], [], [], [], [], canRepair: false);

        TradeWindowRules.BuysFromPlayers(keeper).Should().BeTrue();
        TradeWindowRules.ShowsRepair(keeper).Should().BeFalse();
    }

    private static PlaceSite Inn()
    {
        s_generator.Places[0].TryFindNearest(0, 0, 4, out PlaceSite inn).Should().BeTrue();
        return inn;
    }

    private ExploredMap Map()
    {
        ExploredMap map = new(_directory);
        map.BindWorld(1337UL, "Aria");
        map.TakeLoadedMap(wait: true);
        return map;
    }

    private static void See(ExploredMap map, int tileX, int tileY)
    {
        ChunkWorld2D world = new(s_generator);
        Vector2 middle = new(tileX * Tile, tileY * Tile);
        world.UpdateAroundPosition(middle, chunkRadius: 2, evictionRadius: 4);
        _ = new GeneratedSiteStreamer(world).EnsureAround(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), 2);
        map.RecordAroundPlayer(world, null, middle, 0f, exploreRadiusChunks: 1);
    }
}
