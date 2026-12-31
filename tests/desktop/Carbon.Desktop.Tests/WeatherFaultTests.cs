// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Desktop.Rendering.World.Weathering.Trails;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the sky reaches, where snow lies and what drips, at the places the first cut got wrong (prompt 304).</summary>
public sealed class WeatherFaultTests
{
    private const float Tile = 32f;

    [Fact]
    public void A_cell_of_snow_is_a_place_of_the_world_far_from_its_start()
    {
        Vector2 far = new(1_500_000f, -750_000f);

        (int x, int y) = TerrainShader.SnowCell(far);

        TerrainShader.SnowCell(far + new Vector2(1f, 1f)).Should().Be((x, y), "a cell is 1.5 units wide, whatever the zoom");
        TerrainShader.SnowCell(far + new Vector2(1.5f, 1.5f)).Should().Be((x + 1, y + 1));
    }

    [Fact]
    public void The_shore_a_water_tile_draws_takes_the_weather_of_its_bank()
    {
        (ChunkWorld2D world, int x, int y) = Shore();
        ChunkMeshBuilder builder = new();
        world.Chunks.TryGet(Floor(x), Floor(y), out Chunk2D? chunk).Should().BeTrue();

        new ChunkGeometryBaker().Bake(builder, chunk!, world, VectorArtLibrary.LoadOrDefault()!);

        SkyReachRule.Bank(world, x, y).Should().NotBe(SkyReach.Sheltered);
        builder.Vertices.ToArray().Should().Contain(
            v => v.Band != (int)SkyReach.Sheltered
                && v.Position.X > x * Tile && v.Position.X < (x + 1) * Tile
                && v.Position.Y > y * Tile && v.Position.Y < (y + 1) * Tile,
            "the land drawn inside a water tile gets wet as the bank does");
    }

    [Fact]
    public void A_bridge_deck_without_a_roof_is_open_to_the_sky()
    {
        (ChunkWorld2D world, int x, int y) = Shore();
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBridge);
        world.Buildings.Bridges.IsBridgeAt(x, y).Should().BeTrue();
        world.Chunks.TryGet(Floor(x), Floor(y), out Chunk2D? chunk).Should().BeTrue();
        ChunkSky sky = new();

        sky.Ask(chunk!, world);

        sky[x - (Floor(x) * Chunk2D.Size), y - (Floor(y) * Chunk2D.Size)].Should().NotBe(SkyReach.Sheltered);
    }

    [Fact]
    public void A_lone_pillar_stands_in_the_weather()
    {
        (ChunkWorld2D world, int x, int y) = Land();
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.RoofPillar);
        world.Chunks.TryGet(Floor(x), Floor(y), out Chunk2D? chunk).Should().BeTrue();
        ChunkSky sky = new();

        sky.Ask(chunk!, world);

        OpenPillar.At(world, x, y).Should().BeTrue();
        sky[x - (Floor(x) * Chunk2D.Size), y - (Floor(y) * Chunk2D.Size)].Should().NotBe(SkyReach.Sheltered);
    }

    [Fact]
    public void Eaves_take_their_places_before_the_crowns()
    {
        (ChunkWorld2D world, int x, int y) = Land();
        for (int dy = 0; dy < 5; dy++)
        {
            for (int dx = 0; dx < 6; dx++)
            {
                bool wall = dx is 0 or 5 || dy is 0 or 4;
                world.Buildings.ForcePlaceStructure(x + dx, y + dy, wall ? StructureKind.WoodWall : StructureKind.WoodFloor);
            }
        }

        RectangleF view = new((x - 20) * Tile, (y - 20) * Tile, 40 * Tile, 40 * Tile);
        Houses houses = new(Tile, world.Generator);
        houses.Survey.Refresh(world.Buildings, ViewBounds.Of(view));
        Drips drips = new();
        drips.Begin(in view, sinceRain: 1f);
        for (int i = 0; i < Drips.Most * 2; i++)
        {
            drips.AddCrown(world, Tree(x - 8 + (i % 16), y - 8), new RectangleF((x - 8 + (i % 16)) * Tile, (y - 10) * Tile, 20f, 20f));
        }

        drips.AddEaves(houses, Tile, in view);
        int eaves = drips.Count;
        drips.TakeCrowns();

        eaves.Should().BeGreaterThan(0);
        drips.PlaceAt(0).DriesIn.Should().Be(DripTimetable.EaveSeconds);
        drips.Count.Should().Be(Drips.Most);
    }

    [Theory]
    [InlineData(1f, 0f, 1)]
    [InlineData(1f, 5000f, 0)]
    [InlineData(DripTimetable.CrownSeconds, 0f, 0)]
    public void A_crown_takes_a_place_only_in_view_and_while_it_drips(float sinceRain, float away, int places)
    {
        (ChunkWorld2D world, int x, int y) = Land();
        RectangleF view = new((x - 5) * Tile, (y - 5) * Tile, 10 * Tile, 10 * Tile);
        Drips drips = new();
        drips.Begin(in view, sinceRain);

        drips.AddCrown(world, Tree(x, y), new RectangleF((x * Tile) + away, (y - 2) * Tile, 20f, 20f));
        drips.TakeCrowns();

        drips.Count.Should().Be(places);
    }

    [Fact]
    public void Water_stands_after_thirty_seconds_of_rain_and_not_after_nine()
    {
        (ChunkWorld2D world, _, _) = Land();
        PuddleLayer puddles = new();

        puddles.Follow(world, GroundWeather.Dry.After(9f, GroundWeather.OrdinaryRain, 12f, false).Puddles);
        puddles.Stand.Should().BeFalse();
        puddles.Follow(world, GroundWeather.Dry.After(32f, GroundWeather.OrdinaryRain, 12f, false).Puddles);
        puddles.Stand.Should().BeTrue();
    }

    [Fact]
    public void A_drop_on_a_bridge_deck_splashes_and_rings_no_water()
    {
        (ChunkWorld2D world, int x, int y) = Shore();
        Vector2 at = new((x + 0.5f) * Tile, (y + 0.5f) * Tile);
        using HeadlessGeometry geometry = new();
        DropLanding.Draw(geometry.Batch, world, null, at, 1.5f, ringAge: 0.5f, splashAge: 1f);
        geometry.VertexCount.Should().BeGreaterThan(0, "open water takes a ring");
        geometry.Clear();

        world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBridge);
        DropLanding.Draw(geometry.Batch, world, null, at, 1.5f, ringAge: 0.5f, splashAge: 1f);

        geometry.VertexCount.Should().Be(0);
    }

    private static int Floor(int tile) => (int)System.MathF.Floor(tile / (float)Chunk2D.Size);

    private static MapProp Tree(int x, int y) =>
        MapProp.Create(MapPropKind.OakTree, x, y, x * Tile, y * Tile, 14f, true, 0u, 0u) with { GrowthStage = TreeGrowthStage.Mature };

    private static (ChunkWorld2D World, int X, int Y) Land() => Find(water: false);

    // A water tile with land right beside it.
    private static (ChunkWorld2D World, int X, int Y) Shore() => Find(water: true);

    private static (ChunkWorld2D World, int X, int Y) Find(bool water)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        for (int ring = 0; ring < 200; ring++)
        {
            int tx = ring * 16;
            for (int ty = -ring * 16; ty <= ring * 16; ty += 16)
            {
                world.UpdateAroundPosition(new Vector2(tx * Tile, ty * Tile), chunkRadius: 1, evictionRadius: 2);
                for (int i = 0; i < 16; i++)
                {
                    BiomeKind here = world.Ground.PeekTile(tx + i, ty).Biome;
                    BiomeKind east = world.Ground.PeekTile(tx + i + 1, ty).Biome;
                    bool wet = WaterWading.IsWater(here);
                    bool dryEast = !WaterWading.IsWater(east) && east != BiomeKind.Cavern;
                    if (water ? wet && dryEast : here == BiomeKind.LushPlains && east == BiomeKind.LushPlains)
                    {
                        return (world, tx + i, ty);
                    }
                }
            }
        }

        throw new System.InvalidOperationException("seed 1337 has no such tile near its start");
    }
}
