// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Shores;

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
        world.TryGetChunk(Chunk2D.ToChunkCoord(wx), Chunk2D.ToChunkCoord(wy), out Chunk2D? chunk).Should().BeTrue();
        ChunkGeometryBaker baker = new();

        baker.Bake(new ChunkMeshBuilder(), chunk!, world, art);

        List<ChunkTerrainRenderer.RippleSpot> shore = [.. baker.Ripples.Where(spot => spot.IsShore)];
        shore.Should().NotBeEmpty("a wading spot is framed by a shore");
        foreach (ChunkTerrainRenderer.RippleSpot spot in shore)
        {
            GroundEdge edge = spot.Shore.Edge;
            edge.ToLand.Length().Should().BeApproximately(1f, 1e-4f);
            Vector2 middle = edge.PointAt((edge.From + edge.To) * 0.5f);

            // Across the edge in the direction the foam runs is land.
            Vector2 beyond = middle + (edge.ToLand * 3f);
            WaterWading.IsWater(world.GetTileAtWorld(Tile(beyond.X), Tile(beyond.Y)).Biome)
                .Should().BeFalse($"the wave at {middle} must roll toward land");
        }

        shore.GroupBy(spot => (Tile(spot.Centre.X), Tile(spot.Centre.Y)))
            .Should().OnlyContain(tile => tile.Sum(spot => spot.Shore.Rects) <= ShoreFoamSpots.RectsPerTile);

        int Tile(float value) => (int)MathF.Floor(value / world.TileSize);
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
