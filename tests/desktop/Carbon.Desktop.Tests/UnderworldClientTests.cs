// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Gameplay.Interaction;
using Carbon.App.Hud.Minimap;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.Hud.Status.Targeting;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Underground;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client makes of the underworld and of the two ways between it and the mines (ADR-227).</summary>
public sealed class UnderworldClientTests
{
    private const float TileSize = 32f;
    private const ulong Seed = 1337UL;

    [Fact]
    public void At_TheUnderworld_IsThePlaceOfItsRegion()
    {
        UnderworldWorldGenerator below = Below();

        UndergroundSpot spot = UndergroundPlaces.At(below, -56, -153);

        spot.Place.Should().Be(UndergroundPlace.Deep);
        spot.Region.Should().Be(BiomeKind.SeaOfFire);
    }

    [Fact]
    public void IsRock_OfLava_IsFalseThoughItIsSolid()
    {
        UnderworldWorldGenerator below = Below();

        MapTile lava = Enumerable.Range(0, 64 * 64).Select(i => below.SampleTile(-88 + (i % 64), -185 + (i / 64))).First(tile => tile.IsLava);

        lava.IsSolid.Should().BeTrue();
        CavernRock.IsRock(in lava).Should().BeFalse("lava lies level with the floor and is drawn as fire, not as a wall");
    }

    [Theory]
    [InlineData(StructureKind.DeepShaft, InteractionKind.DescendShaft, "interact.descend_shaft")]
    [InlineData(StructureKind.DeepAscent, InteractionKind.ClimbAscent, "interact.climb_ascent")]
    public void Of_AWayBetweenMineAndUnderworld_IsItsOwnAct(StructureKind way, InteractionKind act, string label)
    {
        StructureAct.Of(way, "caverns", 0, 0).Should().Be(act);
        InteractionPromptWidget.LabelKey(act).Should().Be(label);
    }

    [Fact]
    public void RecordAroundPlayer_ByAnAscent_MarksItOnTheMap()
    {
        UnderworldWorldGenerator below = Below();
        below.TryGetDeepShaft(-1, -1, out (int TileX, int TileY) tile).Should().BeTrue();
        string directory = Path.Combine(Path.GetTempPath(), "carbon-underworld-" + Guid.NewGuid().ToString("N"));
        ChunkWorld2D world = new(below);
        ExploredMap map = new(directory);
        map.BindWorld(Seed, "Aria", "underworld");
        map.TakeLoadedMap(wait: true);
        Vector2 at = new(tile.TileX * TileSize, tile.TileY * TileSize);

        world.UpdateAroundPosition(at, chunkRadius: 2, evictionRadius: 4);
        map.RecordAroundPlayer(world, null, at, 0f, exploreRadiusChunks: 1);

        map.Chunks.Landmarks.Should().Contain(mark =>
            mark.Type == MapLandmarkKind.DeepAscent && mark.TileX == tile.TileX && mark.TileY == tile.TileY);
    }

    [Fact]
    public void Collect_FarFromEveryAscent_PointsFromTheRimToTheNearest()
    {
        UnderworldWorldGenerator below = Below();
        below.TryGetDeepShaft(-1, -1, out (int TileX, int TileY) tile).Should().BeTrue();
        MinimapView view = new(tile.TileX + 60, tile.TileY, 30f, new RectangleF(1000f, 100f, 180f, 180f));
        Span<MinimapIcon> icons = stackalloc MinimapIcon[4];

        int count = MinimapIconCollector.Collect(new ChunkWorld2D(below), [], new NoNpcs(), 0UL, in view, TileSize, icons);

        count.Should().Be(1);
        icons[0].Kind.Should().Be(MinimapIconKind.DeepAscent);
        icons[0].IsRimHint.Should().BeTrue();
    }

    private sealed class NoNpcs : INpcCapabilityLookup
    {
        public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;
    }

    private static UnderworldWorldGenerator Below() => new(Seed, ProceduralWorldGenerator.DefaultFrequency, TileSize);
}
