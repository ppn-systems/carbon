// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rules of the ground (prompt 141): biome fields, spills, the ragged shore, clusters and bending plants.</summary>
public sealed class TerrainGroundAndShoreTests
{
    private const float TileSize = 32f;
    private const int GroundVertices = Chunk2D.Size * Chunk2D.Size * 5;
    private const float Border = Chunk2D.Size * TileSize;

    [Fact]
    public void Bake_TwoLandBiomes_DoNotAverageAcrossTheirBorder()
    {
        VertexColor[] mesh = Bake((x, _) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand, 0);

        // The top right corner of tile (15, 4) and the top left corner of tile (16, 4) are the same point.
        VertexColor grass = mesh[(((4 * Chunk2D.Size) + 15) * 5) + 1];
        VertexColor sand = mesh[((4 * Chunk2D.Size) + 16) * 5];

        grass.Position.Should().Be(sand.Position);
        grass.Color.Should().NotBe(sand.Color);
    }

    [Fact]
    public void Bake_GrassBesideSand_SpillsIntoTheSandOnly()
    {
        VertexColor[] spill = Bake((x, _) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand, 0)[GroundVertices..];

        spill.Should().NotBeEmpty();
        spill.Should().OnlyContain(v => v.Position.X >= 16 * TileSize && v.Position.X <= (16 * TileSize) + 16f);
    }

    [Fact]
    public void Bake_SpillAcrossAChunkBorder_TakesTheColourTheOtherChunkDraws()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.LushPlains : BiomeKind.BeachSand;
        VertexColor[] giving = Bake(Biomes, 0)[..GroundVertices];
        VertexColor[] receiving = Bake(Biomes, 1)[GroundVertices..];

        for (int ly = 1; ly < Chunk2D.Size; ly++)
        {
            float y = ly * TileSize;
            uint drawn = giving.First(v => v.Position.X == Border && v.Position.Y == y).Color;
            receiving.Should().Contain(
                v => v.Position.Z == TerrainShader.Ground && v.Position.X == Border && v.Position.Y == y && v.Color == drawn);
        }
    }

    [Fact]
    public void Strength_Order_IsSnowGrassForestSwampSandRockAsh()
    {
        int[] strengths =
        [
            BiomeBorderBaker.Strength(BiomeKind.FrozenTundra), BiomeBorderBaker.Strength(BiomeKind.LushPlains),
            BiomeBorderBaker.Strength(BiomeKind.AncientForest), BiomeBorderBaker.Strength(BiomeKind.MistySwamp),
            BiomeBorderBaker.Strength(BiomeKind.BeachSand), BiomeBorderBaker.Strength(BiomeKind.RedMesa),
            BiomeBorderBaker.Strength(BiomeKind.VolcanicAshland),
        ];

        strengths.Should().BeInDescendingOrder().And.OnlyHaveUniqueItems().And.OnlyContain(s => s > 0);
        BiomeBorderBaker.Strength(BiomeKind.ShallowWater).Should().Be(0);
        BiomeBorderBaker.CastsShade(BiomeKind.BeachSand).Should().BeFalse();
    }

    [Fact]
    public void Step_AlongAnyShoreLine_IsZeroToFourAndNeverJumpsByMoreThanTwo()
    {
        for (int orientation = 0; orientation < 4; orientation++)
        {
            for (int line = -640; line <= 640; line += 32)
            {
                int previous = ShorelineBaker.Step(line, -200, orientation);
                for (int index = -199; index < 200; index++)
                {
                    int step = ShorelineBaker.Step(line, index, orientation);
                    step.Should().BeOneOf(0, 2, 4);
                    Math.Abs(step - previous).Should().BeLessThanOrEqualTo(2);
                    previous = step;
                }
            }
        }
    }

    [Fact]
    public void Bake_ShoreOnAChunkBorder_BothChunksUseTheSameSteps()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.BeachSand : BiomeKind.ShallowWater;
        VertexColor[] land = Bake(Biomes, 0)[GroundVertices..];
        VertexColor[] water = Bake(Biomes, 1)[GroundVertices..];
        HashSet<int> seen = [];

        for (int segment = 0; segment < Chunk2D.Size * 8; segment++)
        {
            float y = (segment * 4f) + 2f;
            int step = ShorelineBaker.Step(Chunk2D.Size * 32, segment, orientation: 1);
            seen.Add(step);

            // The land chunk fills `step` units with water; the water chunk ends its shelf 10 - step units out.
            float fill = QuadsAt(land, y).Where(q => q.Mark == TerrainShader.WaterGround).Select(q => Border - q.Left).DefaultIfEmpty(0f).Max();
            float shelf = QuadsAt(water, y).Max(q => q.Right) - Border;

            fill.Should().Be(step);
            shelf.Should().Be(10 - step);
        }

        seen.Should().HaveCount(3, "the shore is ragged");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(250)]
    [InlineData(2000)]
    public void DitherCell_FarFromTheSpawn_KeepsOneCellPerArtPixel(int tiles)
    {
        const float ArtPixel = 1.5f;
        long first = (long)(tiles * TileSize / ArtPixel);
        for (int k = 0; k < 64; k++)
        {
            // The middle of the art pixel, where a fragment samples it.
            float at = (first + k + 0.5f) * ArtPixel;

            TerrainShader.DitherCell(new Vector2(at, at), ArtPixel).Should().Be(((int)((first + k) & 3), (int)((first + k) & 3)));
        }
    }

    [Fact]
    public void Bake_OneTileIslet_SharesFourFoamSquaresAmongItsCuts()
    {
        ChunkWorld2D world = new(new BiomeGridGenerator((x, y) => x == 8 && y == 8 ? BiomeKind.BeachSand : BiomeKind.ShallowWater), tileSize: TileSize);
        ChunkGeometryBaker baker = new();

        baker.Bake(new ChunkMeshBuilder(), world.GetOrCreateChunk(0, 0), world, art: null);

        List<ChunkTerrainRenderer.RippleSpot> cuts = [.. baker.Ripples.Where(s => s.IsShore && s.Centre.X is > 8 * TileSize and < 9 * TileSize && s.Centre.Y is > 8 * TileSize and < 9 * TileSize)];
        cuts.Should().HaveCount(4);
        cuts.Sum(s => s.ShoreSquares).Should().Be(ShoreFoamRenderer.SquaresPerTile);
    }

    [Fact]
    public void Layout_AnySeed_MakesRunsWithUnequalGaps()
    {
        Span<(int Cell, int Run, bool Out)> squares = stackalloc (int, int, bool)[ShoreFoamRenderer.SquaresPerTile];
        HashSet<bool> further = [];
        for (uint seed = 0; seed < 500; seed++)
        {
            ShoreFoamRenderer.Layout(seed, squares);
            List<int> gaps = [];
            for (int i = 1; i < squares.Length; i++)
            {
                int step = squares[i].Cell - squares[i - 1].Cell;
                if (squares[i].Run == squares[i - 1].Run)
                {
                    step.Should().Be(1, "a run is unbroken");
                }
                else
                {
                    gaps.Add(step - 1);
                }
            }

            squares[0].Cell.Should().BeGreaterThanOrEqualTo(0);
            squares[^1].Cell.Should().BeLessThan(16);
            gaps.Should().OnlyContain(g => g >= 2);
            gaps.Zip(gaps.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);
            squares.ToArray().GroupBy(q => q.Run).Should().OnlyContain(run => run.Count() <= 3);
            further.Add(squares[0].Out);
        }

        further.Should().HaveCount(2, "some runs lie further out and some do not");
    }

    [Fact]
    public void Bake_BordersWithoutSpecks_AreSmallerMeshes()
    {
        ChunkWorld2D world = new(new BiomeGridGenerator((x, _) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand), tileSize: TileSize);
        ChunkMeshBuilder all = new();
        ChunkMeshBuilder fewer = new();

        new ChunkGeometryBaker().Bake(all, world.GetOrCreateChunk(0, 0), world, art: null);
        new ChunkGeometryBaker { DrawSpecks = false }.Bake(fewer, world.GetOrCreateChunk(0, 0), world, art: null);

        fewer.VertexCount.Should().BeLessThan(all.VertexCount).And.BeGreaterThan(GroundVertices);
    }

    [Fact]
    public void ClusterWeight_FollowsTheNoise()
    {
        TerrainSurface.ClusterWeight(-0.5f).Should().Be(0f);
        TerrainSurface.ClusterWeight(-0.1f).Should().Be(0f);
        TerrainSurface.ClusterWeight(0.2f).Should().BeApproximately(1f, 1e-5f);
        TerrainSurface.ClusterWeight(0.45f).Should().BeApproximately(2.5f, 1e-5f);
        TerrainSurface.ClusterWeight(1f).Should().Be(2.5f);
    }

    [Fact]
    public void BiomeArt_Water_HasNoRingDecal()
    {
        VectorArtLibrary art = LoadArt();
        foreach (BiomeKind biome in new[] { BiomeKind.ShallowWater, BiomeKind.DeepOcean })
        {
            art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt).Should().BeTrue();
            IEnumerable<CompiledVectorShape> shapes = biomeArt!.DetailVariants.SelectMany(v => v)
                .Concat(biomeArt.DecalLayers.SelectMany(l => l.Variants).SelectMany(v => v.Shapes));
            shapes.Should().NotContain(s => s.Kind == VectorShapeKind.Ring, $"a ring on {biome} reads as interface");
        }
    }

    [Fact]
    public void StampTileShapes_BendingGrass_MovesItsTipsAndKeepsItsFeet()
    {
        LoadArt().TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? plains).Should().BeTrue();
        BiomeDecalVariant tuft = plains!.DecalLayers.Single(l => l.Id == "grass").Variants[0];
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampTileShapes(builder, tuft.Shapes, 0f, 0f, TileSize);

        VertexColor[] vertices = builder.Vertices.ToArray();
        float foot = vertices.Max(v => v.Position.Y);
        vertices.Where(v => v.Position.Y >= foot - 0.5f).Should().OnlyContain(v => v.Position.Z == 0f);
        vertices.Where(v => v.Position.Y < foot - 3f).Should().NotBeEmpty().And.OnlyContain(v => v.Position.Z == 1f);
    }

    [Fact]
    public void BiomeArt_ClusteredLayers_NameAField()
    {
        LoadArt().TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? plains).Should().BeTrue();

        plains!.DecalLayers.Single(l => l.Id == "grass").Field.Should().Be(BiomeDecalField.Flora);
        plains.DecalLayers.Single(l => l.Id == "flowers").Field.Should().Be(BiomeDecalField.Flora);
    }

    // The quads (four vertices each, after the triangles that make them) that cover a height.
    private static IEnumerable<(float Left, float Right, float Mark)> QuadsAt(VertexColor[] vertices, float y)
    {
        for (int i = 0; i + 2 < vertices.Length; i += 3)
        {
            Vector3 a = vertices[i].Position;
            Vector3 b = vertices[i + 1].Position;
            Vector3 c = vertices[i + 2].Position;
            if (y > MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) && y < MathF.Max(a.Y, MathF.Max(b.Y, c.Y)))
            {
                yield return (MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Max(a.X, MathF.Max(b.X, c.X)), a.Z);
            }
        }
    }

    private static VertexColor[] Bake(Func<int, int, BiomeKind> biomeAt, int chunkX)
    {
        ChunkWorld2D world = new(new BiomeGridGenerator(biomeAt), tileSize: TileSize);
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker().Bake(builder, world.GetOrCreateChunk(chunkX, 0), world, art: null);
        return builder.Vertices.ToArray();
    }

    private static VectorArtLibrary LoadArt() =>
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available to the tests");

    private sealed class BiomeGridGenerator(Func<int, int, BiomeKind> biomeAt) : IWorldGenerator
    {
        private static readonly Lazy<StructureCatalog> s_structures = new(StructureCatalog.LoadEmbedded);

        public ulong Seed => 1UL;
        public WorldGenerationConfig Settings { get; } = new(1UL, 0.0008f, TileSize);
        public StructureCatalog Structures => s_structures.Value;
        public PointOfInterestResolver? Landmarks => null;
        public CaveEntranceResolver? Caves => null;
        public StructureKind CavePortalKind => StructureKind.None;
        public (int X, int Y) SpawnTile => (0, 0);

        public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
        {
            Chunk2D chunk = new(chunkX, chunkY);
            this.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
            return chunk;
        }

        public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
        {
            chunk.Reset(chunkX, chunkY);
            for (int ly = 0; ly < Chunk2D.Size; ly++)
            {
                for (int lx = 0; lx < Chunk2D.Size; lx++)
                {
                    chunk.SetTile(lx, ly, this.SampleTile((chunkX * Chunk2D.Size) + lx, (chunkY * Chunk2D.Size) + ly));
                }
            }
        }

        public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
        {
        }

        public void ReleaseStream(ulong stream)
        {
        }

        public MapTile SampleTile(int worldX, int worldY) =>
            new(biomeAt(worldX, worldY), 0.5f, 0.5f, 0.5f, IsSolid: false, Variant: 0);

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => this.SampleTile(worldX, worldY);
    }
}
