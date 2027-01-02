// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-228 D11: what the client does with news of a cracked wall.</summary>
public sealed class HiddenChamberNewsTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;
    private const int SearchCells = 40;

    [Fact]
    public void ABlowThatTakesNothing_SaysTheWallNeedsABlast()
    {
        ChunkWorld2D world = World(out HiddenChamberSite chamber);
        MapNewsBench bench = new(world);
        (int x, int y) = chamber.Wall[0];
        float whole = world.Props.TryPeekPropAt(x, y, out MapProp wall) ? wall.Destructibility.CurrentDurability : 0f;

        bench.ApplyPropChanged(x, y, whole, isDestroyed: false, TreeGrowthStage.Mature, heroCouldStrike: true);

        List<HudNotice> notices = [];
        bench.Feedback.DrainHudNotifications(notices);
        notices.Should().ContainSingle().Which.Text.Should().Be(GameText.Get("tool.needs_blast")).And.NotContain("needs_blast", "the words are in the locale");
        Drain(bench).Meshes.Should().BeEmpty("a wall that stands changes nothing drawn");
    }

    [Fact]
    public void AWallBroughtDown_DrawsAndMapsTheChamberAnew()
    {
        ChunkWorld2D world = World(out HiddenChamberSite chamber);
        MapNewsBench bench = new(world);
        (int x, int y) = chamber.Wall[0];

        bench.ApplyPropChanged(x, y, 0f, isDestroyed: true, TreeGrowthStage.Mature, heroCouldStrike: false);

        AssertTheChamberIsQueued(Drain(bench), chamber);
    }

    [Fact]
    public void AChunkThatArrivesWithTheWallDown_DrawsAndMapsTheChamberAnew()
    {
        ChunkWorld2D server = World(out HiddenChamberSite chamber);
        ChunkWorld2D world = World(out _);
        MapNewsBench bench = new(world);
        (int x, int y) = chamber.Wall[0];
        server.PropEdits.Strikes.TryDamagePropAt(x, y, 100_000f, toolHarvestTier: 3, respawnAtTick: 0UL, out _).Should().BeTrue();

        server.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta).Should().BeTrue();
        bench.ApplyChunkRefresh(ChunkDelta.Deserialize(delta!.Serialize(0UL), 0UL, StructureCatalog.LoadEmbedded()));

        AssertTheChamberIsQueued(Drain(bench), chamber);
    }

    private static void AssertTheChamberIsQueued(
        (List<(int, int)> Maps, List<(int, int)> Meshes) drained, HiddenChamberSite chamber)
    {
        (int, int)[] chunks = [.. chamber.Floor.Select(t => (Chunk2D.ToChunkCoord(t.TileX), Chunk2D.ToChunkCoord(t.TileY))).Distinct()];
        drained.Maps.Should().Contain(chunks);
        drained.Meshes.Should().Contain(chunks);
    }

    private static (List<(int, int)> Maps, List<(int, int)> Meshes) Drain(MapNewsBench bench)
    {
        List<(int, int)> maps = [];
        List<(int, int)> meshes = [];
        List<(int, int)> tiles = [];
        bench.World.Changed.DrainChangedChunks(maps, meshes, tiles);
        return (maps, meshes);
    }

    // The first chamber of the seed, with the chunks of its wall and floor streamed in.
    private static ChunkWorld2D World(out HiddenChamberSite chamber)
    {
        ChunkWorld2D world = new(new CavernWorldGenerator(Seed, 0.0008f, TileSize), tileSize: TileSize);
        ICavernPocketSites sites = (ICavernPocketSites)world.Generator;
        chamber = Enumerable.Range(0, SearchCells * SearchCells)
            .Select(i => sites.HiddenChamberOf(i % SearchCells, i / SearchCells))
            .First(site => site is not null)!;
        foreach ((int x, int y) in chamber.Floor.Concat(chamber.Wall))
        {
            _ = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));
        }

        return world;
    }
}
