// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Bosses;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client says about the way out of Skyhaven and a world boss's reward.</summary>
[Collection("GameText")]
public sealed class WorldWayfindingTests
{
    private const float Tile = 32f;

    [Fact]
    public void Balloon_InSkyhaven_IsSouthOfThePlaza()
    {
        ChunkWorld2D world = new(new SkyhavenGenerator(), Tile);

        (int X, int Y)? balloon = new BalloonLocator().Find(world);

        balloon.Should().NotBeNull();
        balloon!.Value.Y.Should().BeGreaterThan(world.SpawnTile.Y, "the quest text says it is south of the plaza");
    }

    [Fact]
    public void Balloon_InTheOverworld_IsWhereSpawnMaterializedIt()
    {
        StructureCatalog structures = StructureCatalog.LoadEmbedded();
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        long now = 5000;
        BalloonLocator locator = new(() => now);
        locator.Find(world).Should().BeNull("nothing is placed yet");

        SkyhavenLayout.MaterializeOverworldSpawnBalloon(world, structures, world.SpawnTile);

        now += 999;
        locator.Find(world).Should().BeNull("a miss is not scanned again within a second");
        now += 1;
        (int x, int y) = locator.Find(world)!.Value;
        world.Buildings.TryGetStructure(x, y, out StructureTile placed).Should().BeTrue();
        placed.Type.Should().Be(StructureKind.AirshipBalloon);
    }

    [Fact]
    public void Collect_BalloonOutOfView_IsPinnedToTheRimTowardsIt()
    {
        RectangleF map = new(1000f, 100f, 180f, 180f);
        MinimapView view = new(0.5f, 0.5f, 30f, map);
        Span<MinimapIcon> icons = stackalloc MinimapIcon[4];

        int count = MinimapIconCollector.Collect(null, new List<RemoteEntityView>(), new NoNpcs(), 0UL, in view, Tile, icons, (0, 200));

        count.Should().Be(1);
        icons[0].Kind.Should().Be(MinimapIconKind.Airship);
        icons[0].IsRimHint.Should().BeTrue();
        icons[0].Position.Y.Should().BeGreaterThan(map.Center.Y, "it lies south");
    }

    [Fact]
    public void Collect_ALoadedWildBalloon_IsMarkedOnlyOnceTheExploredMapHoldsIt()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator);
        WildBalloonSite site = generator.Balloons.GetCell(-1, 0);
        _ = world.Chunks.GetOrCreate(Carbon.Maps.Data.Chunk2D.ToChunkCoord(site.TileX), Carbon.Maps.Data.Chunk2D.ToChunkCoord(site.TileY));
        MinimapView view = new(site.TileX, site.TileY, 30f, new RectangleF(1000f, 100f, 180f, 180f));
        MapLandmark[] seen = [new(site.TileX, site.TileY, MapLandmarkKind.Balloon)];
        Span<MinimapIcon> icons = stackalloc MinimapIcon[32];

        int unseen = MinimapIconCollector.Collect(world, [], new NoNpcs(), 0UL, in view, Tile, icons);
        unseen.Should().Be(0);
        int marked = MinimapIconCollector.Collect(world, [], new NoNpcs(), 0UL, in view, Tile, icons, seen: seen);

        marked.Should().Be(1);
        icons[0].Kind.Should().Be(MinimapIconKind.Airship);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void FirstQuestText_NamesTheKeyThatBoards(string language)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
            _ = localizer.SetLanguage(language);
            GameText.Current = localizer;

            GameText.Format("quest.first_wood.text", new TextArg("key", "F")).Should().Contain(" F ").And.NotContain("{key}");
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData(true, "world_boss.earned")]
    [InlineData(false, "world_boss.not_earned")]
    public void WorldBossPanel_SaysWhetherTheRewardIsEarned(bool qualified, string key) =>
        WorldBossWidget.StandingKey(qualified).Should().Be(key);

    private sealed class NoNpcs : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;
    }
}
