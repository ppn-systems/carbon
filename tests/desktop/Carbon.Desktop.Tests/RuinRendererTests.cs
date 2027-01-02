// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Ruins;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Settlements;
using Carbon.Maps.Underworld;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The tall pieces of the ruins stand among the figures, are seen through, and their embers hold still when asked.</summary>
public sealed class RuinRendererTests
{
    private const float Tile = 32f;

    // The most indices the pieces of one great temple put in the batch, as stated in the pull request.
    private const int TempleIndexLimit = 30_000;

    [Theory]
    [InlineData(StructureKind.HomeHearth, 3)]
    [InlineData(StructureKind.EmberBowl, 3)]
    [InlineData(StructureKind.MinersShelter, 3)]
    [InlineData(StructureKind.RootColumn, 1)]
    [InlineData(StructureKind.GatePillar, 1)]
    [InlineData(StructureKind.LeftThing, 1)]
    [InlineData(StructureKind.KneelingFigure, 1)]
    public async Task A_piece_stands_once_by_the_south_edge_of_its_tiles(StructureKind kind, int wide)
    {
        ChunkWorld2D world = Below();
        Place(world, kind, 10, 12, wide);
        RuinRenderer renderer = new(new HeroSight());

        DepthOrder order = await Collected(renderer, world, Everything).ConfigureAwait(true);

        renderer.Pieces.Length.Should().Be(1);
        renderer.Pieces[0].Foot.Should().Be(new Vector2((10 + (wide * 0.5f)) * Tile, 13 * Tile));
        order.Keys.Length.Should().Be(1);
        order.Keys[0].SortY.Should().Be(13 * Tile);
        order.Keys[0].Kind.Should().Be(DepthKind.RuinPiece);
    }

    [Fact]
    public async Task A_piece_out_of_view_is_not_put_in_the_order()
    {
        ChunkWorld2D world = Below();
        Place(world, StructureKind.RootColumn, 10, 12, 1);
        RuinRenderer renderer = new(new HeroSight());

        DepthOrder order = await Collected(renderer, world, new ViewBounds(2000f, 2000f, 2600f, 2400f)).ConfigureAwait(true);

        renderer.Pieces.Length.Should().Be(1);
        order.Keys.Length.Should().Be(0);
    }

    [Fact]
    public void A_piece_without_its_picture_leaves_its_footing_to_show()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        world.UpdateAroundPosition(new Vector2(320f, 384f), chunkRadius: 1, evictionRadius: 2);
        Place(world, StructureKind.RootColumn, 10, 12, 1);
        RuinRenderer renderer = new(new HeroSight());
        DepthOrder order = new();
        WorldFrame frame = Frame(world, Everything);

        renderer.Collect(in frame, order);

        renderer.Pieces.Length.Should().Be(1);
        order.Keys.Length.Should().Be(0);
        using GeometryCapture capture = new();
        capture.Draw(batch => renderer.Draw(Frame(world, Everything), batch, 0)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(StructureKind.HomeHearth, 3)]
    [InlineData(StructureKind.RootColumn, 1)]
    [InlineData(StructureKind.EmberBowl, 3)]
    [InlineData(StructureKind.GatePillar, 1)]
    [InlineData(StructureKind.MinersShelter, 3)]
    [InlineData(StructureKind.LeftThing, 1)]
    [InlineData(StructureKind.KneelingFigure, 1)]
    public async Task A_hero_behind_a_piece_is_seen_through_it_and_one_before_it_is_not(StructureKind kind, int wide)
    {
        ChunkWorld2D world = Below();
        Place(world, kind, 10, 12, wide);
        HeroSight sight = new();
        RuinRenderer renderer = new(sight);
        _ = await Collected(renderer, world, Everything).ConfigureAwait(true);
        float foot = renderer.Pieces[0].Foot.Y;
        float middle = renderer.Pieces[0].Foot.X;
        using GeometryCapture capture = new();

        byte Alpha(float heroFeet)
        {
            byte most = 0;
            for (int i = 0; i < 8; i++)
            {
                sight.BeginFrame(0.1f, new RectangleF(middle - 7f, heroFeet - 20f, 14f, 20f));
                most = capture.Draw(batch => renderer.Draw(Frame(world, Everything), batch, 0))
                    .Max(v => (byte)(v.Color >> 24));
            }

            return most;
        }

        Alpha(foot - 4f).Should().BeInRange(80, 100, "the hero is behind it");
        Alpha(foot + 12f).Should().Be(byte.MaxValue, "the hero is before it");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task The_embers_of_a_bowl_breathe_unless_motion_or_flashes_are_reduced(bool motion, bool flashes, bool still)
    {
        ChunkWorld2D world = Below();
        Place(world, StructureKind.EmberBowl, 10, 12, 3);
        RuinRenderer renderer = new(new HeroSight());
        _ = await Collected(renderer, world, Everything).ConfigureAwait(true);
        ImpactFeelOptions feel = new(ReduceFlashes: flashes, ReduceMotion: motion);
        using GeometryCapture capture = new();

        uint[] At(float time) => [.. capture
            .Draw(batch => renderer.Draw(Frame(world, Everything, time, feel), batch, 0))
            .Select(v => v.Color)];

        uint[][] pictures = [At(0f), At(1.3f), At(2.9f), At(4.1f)];

        pictures.All(p => p.SequenceEqual(pictures[0])).Should().Be(still);
    }

    [Theory]
    [InlineData(StructureKind.EmberBowl, 3)]
    [InlineData(StructureKind.GatePillar, 1)]
    public void A_piece_shines_once_and_its_light_holds_still_when_asked(StructureKind kind, int wide)
    {
        ChunkWorld2D world = Below();
        Place(world, kind, 10, 12, wide);
        StationFires fires = new();
        using GeometryCapture capture = new();

        List<PointLight> At(float time, bool still, bool steady)
        {
            List<PointLight> lights = [];
            FireScene scene = new(time, Cell: 2f, Rain: 0f, Rich: true, still, steady, CollectLights: true, default);
            RectangleF view = Everything.Rect;
            _ = capture.Draw(batch => fires.Draw(batch, world, lights, in view, in scene));
            return lights;
        }

        List<PointLight> first = At(0f, still: false, steady: false);
        first.Should().ContainSingle();
        At(1.7f, still: false, steady: false).Should().NotEqual(first);
        At(1.7f, still: true, steady: false).Should().Equal(At(0f, still: true, steady: false));
        At(1.7f, still: false, steady: true).Should().Equal(At(0f, still: false, steady: true));
    }

    // Every piece of one great temple, drawn at once: more than any view of it holds.
    [Fact]
    public async Task A_great_temple_stays_under_its_index_limit_and_a_steady_frame_allocates_nothing()
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(1337UL), Tile);
        GreatTempleSites temples = ((IPlaceWorld)world.Generator).Places.OfType<GreatTempleSites>().Single();
        temples.TryFindNearest(0, 0, 3, out PlaceSite site).Should().BeTrue();
        world.UpdateAroundPosition(new Vector2(site.TileX * Tile, site.TileY * Tile), chunkRadius: 2, evictionRadius: 3);
        List<VillagePlacement> placements = [];
        temples.Expand(in site, placements);
        foreach (VillagePlacement p in placements)
        {
            world.Buildings.ForcePlaceStructure(p.X, p.Y, p.Type);
            world.Records.SetRecord(p.X, p.Y, new StructureRecord(
                1UL, (byte)(p.X - p.AnchorX), (byte)(p.Y - p.AnchorY), p.Rotation, StructureKind.None, 0UL));
        }

        ViewBounds whole = new ViewBounds(site.TileX * Tile, site.TileY * Tile, site.TileX * Tile, site.TileY * Tile).Grown(600f);
        HeroSight sight = new();
        RuinRenderer renderer = new(sight);
        DepthOrder order = await Collected(renderer, world, whole).ConfigureAwait(true);
        using GeometryCapture capture = new();
        order.Keys.Length.Should().BeGreaterThan(8, "a great temple has its columns, bowls and gates");
        int indices = 0;
        for (int i = 0; i < order.Keys.Length; i++)
        {
            int index = order.Keys[i].Index;
            indices += capture.Triangles(batch => renderer.Draw(Frame(world, whole), batch, index)).Indices.Count;
        }

        indices.Should().BeLessThan(TempleIndexLimit);

        WorldFrame frame = Frame(world, whole);
        capture.Batch.Begin();
        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, _ =>
        {
            sight.BeginFrame(0.016f, default);
            order.Gather(null, null);
            renderer.Collect(in frame, order);
            ReadOnlySpan<DepthKey> keys = order.Sorted();
            for (int i = 0; i < keys.Length; i++)
            {
                renderer.Draw(in frame, capture.Batch, keys[i].Index);
            }
        });
        capture.Batch.End();

        window.Bytes.Should().Be(0L, window.ToString());
    }

    private static ViewBounds Everything => new(-1000f, -1000f, 2000f, 2000f);

    private static ChunkWorld2D Below()
    {
        ChunkWorld2D world = new(new UnderworldWorldGenerator(1337UL), Tile);
        world.UpdateAroundPosition(new Vector2(320f, 384f), chunkRadius: 1, evictionRadius: 2);
        return world;
    }

    // A piece and, for a wide one, the records that name its west tile.
    private static void Place(ChunkWorld2D world, StructureKind kind, int x, int y, int wide)
    {
        for (int part = 0; part < wide; part++)
        {
            world.Buildings.ForcePlaceStructure(x + part, y, kind);
            world.Records.SetRecord(x + part, y, new StructureRecord(1UL, (byte)part, 0, StructureRotation.North, StructureKind.None, 0UL));
        }
    }

    private static WorldFrame Frame(ChunkWorld2D world, ViewBounds view, float time = 0f, ImpactFeelOptions? feel = null) => new()
    {
        Chunks = world,
        View = view,
        Time = time,
        Feel = feel ?? ImpactFeelOptions.Default,
        Quality = GraphicsQuality.High,
    };

    private static async Task<DepthOrder> Collected(RuinRenderer renderer, ChunkWorld2D world, ViewBounds view)
    {
        DepthOrder order = new();
        WorldFrame frame = Frame(world, view);
        renderer.Collect(in frame, order);
        await renderer.Pictures.Painting.ConfigureAwait(true);
        order.Gather(null, null);
        frame = Frame(world, view);
        renderer.Collect(in frame, order);
        return order;
    }
}
