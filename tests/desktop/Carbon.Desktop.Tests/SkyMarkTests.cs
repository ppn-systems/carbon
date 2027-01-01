// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.World.Terrain;
using Carbon.App.Rendering.World.Terrain.Baking;
using Carbon.App.Rendering.World.Terrain.Marks;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the baker says the sky does to a place, and that the frame says how much (prompt 304 D3).</summary>
public sealed class SkyMarkTests
{
    private const float Tile = 32f;

    private static readonly IVectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

    [Fact]
    public void The_floor_under_a_roof_stays_dry()
    {
        (ChunkWorld2D world, int x, int y) = House();

        ReadOnlySpan<GroundVertex> baked = Bake(world, x, y);

        world.Buildings.Roofs.IsRoofedAt(x + 2, y + 2).Should().BeTrue();
        foreach (GroundVertex vertex in baked)
        {
            if (Inside(vertex.Position, x + 1, y + 1, x + 5, y + 4, margin: 1f))
            {
                vertex.Band.Should().Be((int)SkyReach.Sheltered);
            }
        }

        baked.ToArray().Should().Contain(v => v.Band == (int)SkyReach.Wets, "the ground around the house gets wet");
    }

    // The chunk is asked a patch at a time: it must say of every tile what the roofs themselves say.
    [Fact]
    public void A_chunk_asked_in_patches_agrees_with_every_tile_asked_alone()
    {
        (ChunkWorld2D world, int x, int y) = House();
        world.Buildings.ForcePlaceStructure(x + 8, y + 2, StructureKind.WoodWall);
        Chunk2D chunk = world.Chunks.GetOrCreate(x / Chunk2D.Size, y / Chunk2D.Size);
        ChunkSky sky = new();

        sky.Ask(chunk, world);

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                bool roofed = world.Buildings.Roofs.IsRoofedAt((chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly);
                sky[lx, ly].Should().Be(SkyReachRule.Of(in chunk.GetTile(lx, ly), roofed), $"tile {lx},{ly}");
            }
        }
    }

    [Theory]
    [InlineData(BiomeKind.FrozenTundra, (int)SkyReach.Snows)]
    [InlineData(BiomeKind.LushPlains, (int)SkyReach.Wets)]
    [InlineData(BiomeKind.BeachSand, (int)SkyReach.Soaks)]
    [InlineData(BiomeKind.ShallowWater, (int)SkyReach.Sheltered)]
    [InlineData(BiomeKind.Cavern, (int)SkyReach.Sheltered)]
    public void The_sky_does_to_a_land_what_its_kind_says(BiomeKind biome, int expected)
    {
        SkyReach reach = (SkyReach)expected;
        SkyReachRule.Of(new MapTile(biome, 0f, 0f, 0f, false, 0), roofed: false).Should().Be(reach);
        SkyReachRule.Of(new MapTile(biome, 0f, 0f, 0f, false, 0), roofed: true).Should().Be(SkyReach.Sheltered);
        SkyReachRule.Upright(reach).Should().Be(reach == SkyReach.Snows ? SkyReach.Sheltered : reach);
    }

    [Fact]
    public void A_baked_vertex_has_sixteen_bytes_and_a_band_keeps_what_its_mark_means()
    {
        ChunkMeshBuilder builder = new();
        builder.AddRectangle(new RectangleF(0f, 0f, 10f, 10f), new ColorRgba(1, 2, 3, 255), TerrainShader.WaterGround);
        builder.LiftToBand(0, (int)SkyReach.Snows);

        GroundVertex.Layout.Stride.Should().Be(16u);
        builder.Vertices.ToArray().Should().OnlyContain(v =>
            v.Band == (int)SkyReach.Snows && v.Kind == TerrainShader.WaterGround);
    }

    [Fact]
    public void Snow_lies_on_the_upper_part_of_what_stands()
    {
        ChunkMeshBuilder builder = new();
        builder.AddRectangle(new RectangleF(0f, 0f, 10f, 4f), new ColorRgba(1, 2, 3, 255));
        builder.AddRectangle(new RectangleF(0f, 16f, 10f, 4f), new ColorRgba(1, 2, 3, 255));
        builder.LiftTop(0, (int)SkyReach.Snows, (int)SkyReach.Sheltered, 0.3f);

        builder.Vertices.ToArray().Should().OnlyContain(v => v.Band == (int)(v.Position.Y <= 6f ? SkyReach.Snows : SkyReach.Sheltered));
    }

    [Fact]
    public void Dry_ground_is_drawn_as_before()
    {
        ColorRgba grass = new(90, 160, 80, 200);

        GroundWeather.Dry.Wet.Should().Be(0f);
        GroundWeather.Dry.Snow.Should().Be(0f);
        WetTone.Of(grass, 0f).Should().Be(grass);
        TerrainShader.SnowCovers(3, 7, 0f).Should().BeFalse();
    }

    [Fact]
    public void Wet_ground_is_about_a_quarter_darker_and_bluer()
    {
        ColorRgba wet = WetTone.Of(new ColorRgba(200, 200, 200, 90), 1f);

        wet.Should().Be(new ColorRgba(147, 155, 172, 90));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(150_000)]
    public void Full_snow_takes_about_85_of_the_ground_in_clumps_wherever_it_is(int far)
    {
        int covered = 0;
        int lessCovered = 0;
        int alone = 0;
        const int Side = 400;
        for (int y = 0; y < Side; y++)
        {
            for (int x = 0; x < Side; x++)
            {
                if (TerrainShader.SnowCovers(far + x, far + y, 1f))
                {
                    covered++;
                    alone += TerrainShader.SnowCovers(far + x + 1, far + y, 1f) || TerrainShader.SnowCovers(far + x, far + y + 1, 1f) ? 0 : 1;
                }

                lessCovered += TerrainShader.SnowCovers(far + x, far + y, 0.5f) ? 1 : 0;
            }
        }

        (covered / (float)(Side * Side)).Should().BeApproximately(0.85f, 0.04f);
        (lessCovered / (float)(Side * Side)).Should().BeLessThan(0.5f).And.BeGreaterThan(0.1f);
        (alone / (float)covered).Should().BeLessThan(0.02f, "clumps, not specks");
    }

    [Fact]
    public void A_change_of_weather_bakes_no_chunk()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using ChunkTerrainRenderer renderer = new(device, s_art, new ManualClock());
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        world.UpdateAroundPosition(Vector2.Zero, 3, 5);
        RectangleF view = new(-200f, -200f, 400f, 400f);
        for (int frame = 0; frame < 60; frame++)
        {
            renderer.Prepare(world, in view);
        }

        int still = renderer.Statistics.Count;
        GroundWeather ground = GroundWeather.Dry;
        foreach (float rain in (ReadOnlySpan<float>)[0f, 0.7f, 0f])
        {
            for (int frame = 0; frame < 60; frame++)
            {
                ground = ground.After(5f, rain, 12f, false);
                renderer.SetWeather(in ground, Vector3.One);
                renderer.Prepare(world, in view);
            }
        }

        renderer.Statistics.Count.Should().Be(still);
    }

    [Fact]
    public void Wet_paving_shines_and_grass_and_floors_under_a_roof_do_not()
    {
        (ChunkWorld2D world, int x, int y) = House();
        for (int i = 0; i < 4; i++)
        {
            world.Buildings.ForcePlaceStructure(x + 8 + i, y + 2, StructureKind.StoneFloor);
        }

        GroundVertex[] baked = Bake(world, x, y);

        baked.Should().Contain(v => Inside(v.Position, x + 8, y + 2, x + 12, y + 3, 1f) && v.Band == (int)SkyReach.Paved);
        baked.Where(v => v.Band == (int)SkyReach.Paved).Should()
            .OnlyContain(v => !Inside(v.Position, x + 1, y + 1, x + 5, y + 4, 1f), "a floor under a roof stays dry and dull")
            .And.OnlyContain(v => v.Position.X >= ((x + 8) * Tile) - 8f, "grass only darkens");
        SkyReachRule.Floor(SkyReach.Soaks).Should().Be(SkyReach.Paved);
        SkyReachRule.Floor(SkyReach.Sheltered).Should().Be(SkyReach.Sheltered);
        SkyReachRule.Floor(SkyReach.Snows).Should().Be(SkyReach.Snows);
    }

    [Fact]
    public void No_shining_run_is_shorter_than_three_cells_however_wet_the_street_is()
    {
        int shortest = int.MaxValue;
        for (int step = 0; step <= 100; step++)
        {
            for (int y = 0; y < 40; y += 2)
            {
                int run = 0;
                for (int x = -300; x <= 300; x++)
                {
                    if (TerrainShader.Shines(x, y, step / 100f) && x < 300)
                    {
                        run++;
                        continue;
                    }

                    // A run cut by the edge of the field is not a run of its own.
                    if (run > 0 && x - run > -300 && x < 300)
                    {
                        shortest = Math.Min(shortest, run);
                    }

                    run = 0;
                }
            }
        }

        shortest.Should().Be(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(150_000)]
    public void A_drying_street_never_gains_a_shining_cell(int far)
    {
        const int Side = 400;
        const int Steps = 40;
        int[] shining = new int[Steps + 1];
        int gained = 0;
        for (int y = 0; y < Side; y++)
        {
            for (int x = -Side / 2; x < Side / 2; x++)
            {
                bool wetter = TerrainShader.Shines(far + x, far + y, 1f);
                shining[Steps] += wetter ? 1 : 0;
                for (int step = Steps - 1; step >= 0; step--)
                {
                    bool now = TerrainShader.Shines(far + x, far + y, step / (float)Steps);
                    shining[step] += now ? 1 : 0;
                    gained += now && !wetter ? 1 : 0;
                    wetter = now;
                }
            }
        }

        gained.Should().Be(0);
        (shining[Steps] / (float)(Side * Side)).Should().BeInRange(0.03f, 0.125f, "one cell in eight at most");
        shining[Steps * 2 / 3].Should().BeLessThan(shining[Steps] * 3 / 4).And.BeGreaterThan(0, "the runs shorten");
        shining[Steps / 3].Should().Be(0, "the shine is gone before the darker tone");
    }

    private static bool Inside(Vector2 at, int left, int top, int right, int bottom, float margin) =>
        at.X > (left * Tile) + margin && at.X < (right * Tile) - margin && at.Y > (top * Tile) + margin && at.Y < (bottom * Tile) - margin;

    // A house of six by five tiles on open land, well inside one chunk.
    private static (ChunkWorld2D World, int X, int Y) House()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL), Tile);
        world.UpdateAroundPosition(new Vector2(0f, 0f), 3, 5);
        const int Left = 2;
        const int Top = 2;
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                bool wall = x is 0 or 5 || y is 0 or 4;
                world.Buildings.ForcePlaceStructure(Left + x, Top + y, wall ? StructureKind.WoodWall : StructureKind.WoodFloor);
            }
        }

        return (world, Left, Top);
    }

    private static GroundVertex[] Bake(ChunkWorld2D world, int tileX, int tileY)
    {
        world.Chunks.TryGet(tileX / Chunk2D.Size, tileY / Chunk2D.Size, out Chunk2D? chunk).Should().BeTrue();
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker().Bake(builder, chunk!, world, s_art);
        return builder.Vertices.ToArray();
    }
}
