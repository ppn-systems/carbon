// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Shoreline foam (docs/art/graphics-quality.md, water): every shore segment gets a wave that runs up to it, travelling
/// along the coast.
/// </summary>
public sealed class ShorelineFoamTests
{
    [Fact]
    public void Bake_ShallowWaterByAShore_PutsFoamOnRealShoreSegments()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art is required");
        ProceduralWorldGenerator generator = new(1337UL);
        ChunkWorld2D world = new(generator);
        (int sx, int sy) = generator.SpawnTile;
        BiomeLocator.TryFind(generator, BiomeKind.ShallowWater, sx, sy, 2400, out int wx, out int wy).Should().BeTrue();
        Vector2 pos = new((wx + 0.5f) * world.TileSize, (wy + 0.5f) * world.TileSize);
        world.UpdateAroundPosition(pos, chunkRadius: 1, evictionRadius: 400);
        world.Chunks.TryGet(Chunk2D.ToChunkCoord(wx), Chunk2D.ToChunkCoord(wy), out Chunk2D? chunk).Should().BeTrue();
        ChunkGeometryBaker baker = new();

        baker.Bake(new ChunkMeshBuilder(), chunk!, world, art);

        List<ChunkTerrainRenderer.ShoreSpot> shore = [.. baker.ShoreSpots];
        shore.Should().NotBeEmpty("a wading spot is framed by a shore");
        foreach (ChunkTerrainRenderer.ShoreSpot spot in shore)
        {
            GroundEdge edge = spot.Shore.Edge;
            edge.ToLand.Length().Should().BeApproximately(1f, 1e-4f);
            Vector2 middle = edge.PointAt((edge.From + edge.To) * 0.5f);

            // Across the edge in the direction the foam runs is land.
            Vector2 beyond = middle + (edge.ToLand * 3f);
            WaterWading.IsWater(world.Chunks.LoadTile(Tile(beyond.X), Tile(beyond.Y)).Biome)
                .Should().BeFalse($"the wave at {middle} must roll toward land");
        }

        shore.GroupBy(spot => (Tile(spot.Centre.X), Tile(spot.Centre.Y)))
            .Should().OnlyContain(tile => tile.Sum(spot => spot.Shore.Rects) <= ShoreFoamSpots.RectsPerTile);

        int Tile(float value) => (int)MathF.Floor(value / world.TileSize);
    }

    [Fact]
    public void Rects_SurfWithFewRectangles_DrawsTheFoamOfEveryDashBeforeAnyWetSand()
    {
        GroundEdge edge = new(0f, 64f, 0f, 0f, 1, false);
        ShoreFoamSpot surf = new(edge, new ShoreCorners(0, 0, -ShoreLine.Bound, -ShoreLine.Bound), ShoreFoam.Surf, 0, 42, 0, 5);
        Span<(RectangleF Area, ColorRgba Color)> rects = stackalloc (RectangleF, ColorRgba)[ShoreFoamSpots.RectsPerTile];
        int wet = 0;

        for (int frame = 0; frame < 400; frame++)
        {
            float time = frame / 60f;
            int thin = Foam(surf with { Foam = ShoreFoam.Thin }, time, rects, out _);

            // Thin foam leaves no wet band, so it shows what the foam alone takes.
            Foam(surf, time, rects, out int darker).Should().Be(thin, $"at {time} s");
            wet += darker;
        }

        wet.Should().BePositive("what the foam leaves over goes to the wet band");

        static int Foam(ShoreFoamSpot shore, float time, Span<(RectangleF Area, ColorRgba Color)> rects, out int wet)
        {
            ChunkTerrainRenderer.ShoreSpot spot = new(new Vector2(16f, 16f), 77, shore);
            int count = ShoreFoamRenderer.Rects(in spot, time, 32f, still: false, rects);
            int foam = 0;
            for (int i = 0; i < count; i++)
            {
                foam += rects[i].Color.R > 128 ? 1 : 0;
            }

            wet = count - foam;
            return foam;
        }
    }

    [Fact]
    public void Wave_OverOneCycle_RunsInThenFades()
    {
        float previousRun = -1f;
        for (int i = 0; i <= 100; i++)
        {
            (float run, float alpha) = ShoreFoamRenderer.Wave(i / 100f);
            run.Should().BeGreaterThanOrEqualTo(previousRun, "the foam only moves toward the shore");
            previousRun = run;
            alpha.Should().BeInRange(0f, 1f);
        }

        ShoreFoamRenderer.Wave(0f).Alpha.Should().Be(0f, "it starts unseen");
        ShoreFoamRenderer.Wave(0.999f).Alpha.Should().BeLessThan(0.05f, "and dissolves before the next wave");
        ShoreFoamRenderer.Wave(1.9f / 3.2f).Run.Should().BeApproximately(1f, 1e-4f, "it reaches the shore after 1.9 s");
    }

    [Fact]
    public void Phase_AlongTheCoast_TravelsWithXPlusY()
    {
        const float Tile = 32f;
        float here = ShoreFoamRenderer.Phase(10f, new Vector2(64f, 0f), Tile);

        ShoreFoamRenderer.Phase(10f, new Vector2(0f, 64f), Tile).Should().BeApproximately(here, 1e-5f);
        ShoreFoamRenderer.Phase(10f, new Vector2(128f, 0f), Tile).Should().NotBeApproximately(here, 0.05f);
    }

    [Fact]
    public void Wave_EveryFrame_AllocatesNothing()
    {
        AllocationResult window = AllocationProbe.Measure(2000, warmupIterations: 2000, i =>
            _ = ShoreFoamRenderer.Wave(ShoreFoamRenderer.Phase(i * 0.016f, new Vector2(i, i), 32f)));

        window.Bytes.Should().Be(0, $"every shore segment samples its wave every frame ({window})");
    }
}
