// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Atmospherics.Weather;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Baking;
using Carbon.Desktop.Rendering.World.Terrain.Seams;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The rules of the ground (prompt 141): biome fields, seams, the shore's line, clusters and bending plants.</summary>
public sealed class TerrainGroundAndShoreTests
{
    private const float TileSize = 32f;
    private const int GroundVertices = Chunk2D.Size * Chunk2D.Size * 5;
    private const int GroundIndices = Chunk2D.Size * Chunk2D.Size * 12;
    private const float Border = Chunk2D.Size * TileSize;

    [Fact]
    public void Bake_TwoLandBiomes_DoNotAverageAcrossTheirBorder()
    {
        GroundVertex[] mesh = Bake((x, _) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand, 0);

        // The top right corner of tile (15, 4) and the top left corner of tile (16, 4) are the same point.
        GroundVertex grass = mesh[(((4 * Chunk2D.Size) + 15) * 5) + 1];
        GroundVertex sand = mesh[((4 * Chunk2D.Size) + 16) * 5];

        grass.Position.Should().Be(sand.Position);
        grass.Color.Should().NotBe(sand.Color);
    }

    [Fact]
    public void Bake_GrassBesideSand_ReachesBothSidesWithinTheBound()
    {
        static BiomeKind Biomes(int x, int y) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand;
        const float Seam = 16 * TileSize;

        // The line, then patches: the line stays within its bound, patches within ten art pixels beyond it.
        GroundVertex[] line = Bake(Biomes, 0, detail: false)[GroundVertices..];
        GroundVertex[] all = Bake(Biomes, 0)[GroundVertices..];

        line.Should().Contain(v => v.Position.X < Seam - ArtPixels.Size).And.Contain(v => v.Position.X > Seam + ArtPixels.Size);
        line.Should().OnlyContain(v => MathF.Abs(v.Position.X - Seam) <= (SeamLine.Bound * ArtPixels.Size) + ArtPixels.Size);
        all.Should().OnlyContain(v => MathF.Abs(v.Position.X - Seam) <= (SeamLine.Bound + 11) * ArtPixels.Size);
    }

    [Fact]
    public void Bake_SeamOnAChunkBorder_EachChunkDrawsItsSideOfTheSameLine()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.LushPlains : BiomeKind.BeachSand;
        GroundVertex[] grass = Triangles(Biomes, 0)[GroundIndices..];
        GroundVertex[] sand = Triangles(Biomes, 1)[GroundIndices..];
        float seam = ArtPixels.Snap(Border);
        HashSet<int> seen = [];

        for (int row = 0; row < ArtPixels.At(Border); row++)
        {
            int depth = SeamLine.Offset(ArtPixels.At(Border), row);
            float y = (row + 0.5f) * ArtPixels.Size;
            seen.Add(depth);

            if (depth > 0)
            {
                QuadsAt(sand, y).Max(q => q.Right).Should().Be(seam + (depth * ArtPixels.Size), $"row {row}");
            }
            else if (depth < 0)
            {
                QuadsAt(grass, y).Min(q => q.Left).Should().Be(seam + (depth * ArtPixels.Size), $"row {row}");
            }
        }

        seen.Should().HaveCountGreaterThan(8).And.Contain(d => d > 3).And.Contain(d => d < -3);
    }

    [Fact]
    public void Bake_SeamPatches_GatherInClustersWithBareStretchesBetween()
    {
        static BiomeKind Biomes(int x, int y) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand;
        GroundVertex[] line = Bake(Biomes, 0, detail: false)[GroundVertices..];
        GroundVertex[] all = Bake(Biomes, 0)[GroundVertices..];
        HashSet<Vector2> drawn = [.. line.Select(v => v.Position)];

        List<int> tiles = [.. all.Where(v => !drawn.Contains(v.Position)).Select(v => (int)(v.Position.Y / TileSize)).Distinct().Order()];

        tiles.Should().HaveCountGreaterThan(5);
        tiles.Zip(tiles.Skip(1)).Should().OnlyContain(pair => pair.Second - pair.First >= 2, "a bare tile lies between clusters");
    }

    [Fact]
    public void SeamPlants_AnySide_StayInTheCellThatBakesThem()
    {
        VectorArtLibrary art = LoadArt();
        ChunkMeshBuilder builder = new();
        const float Corner = 320f;
        int stamped = 0;

        for (int along = 0; along < 300; along++)
        {
            bool upright = along % 2 == 0;
            int inland = along % 4 < 2 ? 1 : -1;
            float far = inland > 0 ? Corner : Corner + TileSize;
            GroundEdge edge = new(Corner, Corner + TileSize, far, far, inland, upright);
            SeamEdge seam = new(edge, BiomeKind.LushPlains, BiomeKind.BeachSand, default, default, along, (uint)(along * 7919));
            foreach (BiomeKind biome in new[] { BiomeKind.LushPlains, BiomeKind.BeachSand })
            {
                builder.Clear();
                SeamPlants.Stamp(builder, Corner, Corner, TileSize, in seam, biome, art);
                stamped += builder.VertexCount;
                foreach (GroundVertex vertex in builder.Vertices)
                {
                    vertex.Position.X.Should().BeInRange(Corner, Corner + TileSize);
                    vertex.Position.Y.Should().BeInRange(Corner, Corner + TileSize);
                }
            }
        }

        stamped.Should().BePositive();
    }

    [Fact]
    public void Strength_Order_IsSnowGrassForestSwampSandRockAsh()
    {
        int[] strengths =
        [
            SeamStrength.Of(BiomeKind.FrozenTundra), SeamStrength.Of(BiomeKind.LushPlains),
            SeamStrength.Of(BiomeKind.AncientForest), SeamStrength.Of(BiomeKind.MistySwamp),
            SeamStrength.Of(BiomeKind.BeachSand), SeamStrength.Of(BiomeKind.RedMesa),
            SeamStrength.Of(BiomeKind.VolcanicAshland),
        ];

        strengths.Should().BeInDescendingOrder().And.OnlyHaveUniqueItems().And.OnlyContain(s => s > 0);
        SeamStrength.Of(BiomeKind.ShallowWater).Should().Be(0);
        SeamStrength.CastsShade(BiomeKind.BeachSand).Should().BeFalse();
    }

    [Fact]
    public void ShoreLine_AnywhereInTheWorld_StaysInItsBoundAndStepsOnePixelAtMost()
    {
        for (int row = -3000; row <= 3000; row += 97)
        {
            for (int i = -400; i < 400; i++)
            {
                int here = Line(i, row);
                here.Should().BeInRange(-ShoreLine.Bound, ShoreLine.Bound);
                Math.Abs(Line(i + 1, row) - here).Should().BeLessThanOrEqualTo(1);
                Math.Abs(Line(i, row + 1) - here).Should().BeLessThanOrEqualTo(1);
            }
        }
    }

    [Fact]
    public void ShoreLine_OverFourTiles_TakesAtLeastFourPlaces()
    {
        int run = (int)(4 * TileSize / ArtPixels.Size);
        for (int row = -2000; row <= 2000; row += 53)
        {
            for (int start = -900; start < 900; start += 11)
            {
                Enumerable.Range(start, run).Select(i => Line(i, row)).Distinct().Should().HaveCountGreaterThanOrEqualTo(4);
                Enumerable.Range(start, run).Select(i => Line(row, i)).Distinct().Should().HaveCountGreaterThanOrEqualTo(4);
            }
        }
    }

    [Fact]
    public void ShoreLine_EveryEdgeAndCorner_StaysInItsBoundAndStepsOnePixelAtMost()
    {
        ShoreCorners[] ends = [new(0, 0, -3, -3), new(1, 1, -3, -3), new(-1, -1, -3, -3), new(1, -1, 0, 0), new(0, 0, 0, -3)];
        for (int tile = -200; tile < 200; tile++)
        {
            float from = tile * TileSize;
            float perp = tile * 7 % 61 * TileSize;
            foreach (GroundEdge edge in new GroundEdge[]
            {
                new(from, from + TileSize, perp, perp, 1, false), new(from, from + TileSize, perp, perp, -1, true),
                new(from, from + TileSize, perp, perp + TileSize, 1, false), new(from, from + TileSize, perp + TileSize, perp, -1, false),
            })
            {
                foreach (ShoreCorners corners in ends)
                {
                    int first = ArtPixels.At(from) + 1;
                    int previous = ShoreLine.At(in edge, first, in corners);
                    for (int column = first; column < ArtPixels.At(from + TileSize); column++)
                    {
                        int line = ShoreLine.At(in edge, column, in corners);
                        line.Should().BeInRange(-ShoreLine.Bound, ShoreLine.Bound);
                        Math.Abs(line - previous).Should().BeLessThanOrEqualTo(1, $"tile {tile}, column {column}");
                        previous = line;
                    }
                }
            }
        }
    }

    [Fact]
    public void ShoreBands_NoInnerEnd_RunsParallelToATileEdgeForMoreThanTwoTiles()
    {
        int twoTiles = (int)(2 * TileSize / ArtPixels.Size);
        foreach ((int least, int most, uint salt) in new[] { (3, 10, 0x11u), (2, 4, 0x12u), (4, 10, 0x13u), (5, 9, 0x21u), (3, 9, 0x31u) })
        {
            for (int row = -1500; row <= 1500; row += 61)
            {
                int same = 0;
                for (int i = -600; i < 600; i++)
                {
                    bool parallel = Line(i, row) + ShoreLine.Reach(i, row, least, most, salt) ==
                        Line(i + 1, row) + ShoreLine.Reach(i + 1, row, least, most, salt);
                    same = parallel ? same + 1 : 0;
                    same.Should().BeLessThanOrEqualTo(twoTiles, $"salt {salt}, row {row}, pixel {i}");
                }
            }
        }
    }

    [Fact]
    public void Bake_ShoreOnAChunkBorder_EachChunkDrawsItsSideOfTheSameLine()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.BeachSand : BiomeKind.ShallowWater;
        GroundVertex[] land = Triangles(Biomes, 0)[GroundIndices..];
        GroundVertex[] water = Triangles(Biomes, 1)[GroundIndices..];
        float coast = ArtPixels.Snap(Border);
        HashSet<int> seen = [];

        for (int row = 0; row < ArtPixels.At(Border); row++)
        {
            int line = Line(ArtPixels.At(Border), row);
            float y = (row + 0.5f) * ArtPixels.Size;
            seen.Add(line);

            // Positive is water over the land, negative land out over the water.
            if (line > 0)
            {
                QuadsAt(land, y).Where(q => q.Mark == TerrainShader.WaterGround).Min(q => q.Left)
                    .Should().Be(coast - (line * ArtPixels.Size), $"row {row}");
                QuadsAt(water, y).Should().NotContain(q => q.Mark == TerrainShader.Ground, $"row {row}");
            }
            else
            {
                QuadsAt(land, y).Should().NotContain(q => q.Mark == TerrainShader.WaterGround && q.Left < coast - 0.01f, $"row {row}");
                if (line < 0)
                {
                    QuadsAt(water, y).Where(q => q.Mark == TerrainShader.Ground).Max(q => q.Right)
                        .Should().Be(coast - (line * ArtPixels.Size), $"row {row}");
                }
            }

            // The water chunk's shallows end their reach past the same line.
            float shallows = QuadsAt(water, y).Where(q => q.Mark == TerrainShader.WaterGround && q.Right < Border + (TileSize * 0.9f))
                .Max(q => q.Right);
            (((shallows - coast) / ArtPixels.Size) + line).Should().BeInRange(3f, 11f, $"row {row}");
        }

        seen.Should().HaveCountGreaterThanOrEqualTo(5, "the shore is ragged");
    }

    [Fact]
    public void Bake_DiagonalCoast_ShallowsFollowTheDrawnLineInSmallSteps()
    {
        GroundVertex[] mesh = Triangles((x, y) => x + y < Chunk2D.Size ? BiomeKind.BeachSand : BiomeKind.ShallowWater, 0)[GroundIndices..];
        float previous = float.NaN;
        int columns = 0;

        // The coast climbs to the north east; the far end of the shallows is the lowest water drawn in a column.
        for (int column = ArtPixels.At(4 * TileSize); column < ArtPixels.At(27 * TileSize); column++)
        {
            float x = (column + 0.5f) * ArtPixels.Size;
            float far = Lowest(mesh, x, TerrainShader.WaterGround);
            if (!float.IsNaN(previous))
            {
                MathF.Abs(far - previous).Should().BeLessThanOrEqualTo((2 * ArtPixels.Size) + 0.01f, $"column {column}");
            }

            previous = far;
            columns++;
        }

        columns.Should().BeGreaterThan(400);
    }

    [Theory]
    [InlineData(BiomeKind.SkyAbyss, 0, false)]
    [InlineData(BiomeKind.BeachSand, 1, false)]
    [InlineData(BiomeKind.BeachSand, 0, true)]
    public void Paint_TileBesideTheEndOfAShore_GetsItsBandsOnlyOnTheSameGround(BiomeKind biome, byte height, bool painted)
    {
        // Sand meets water along x = 16 and the coast ends at row 16: the band's round cap reaches into the tile under test.
        ChunkWorld2D world = new(
            new BiomeGridGenerator(
                (x, y) => y >= 16 ? biome : x >= 16 ? BiomeKind.ShallowWater : BiomeKind.BeachSand,
                (_, y) => y >= 16 ? height : (byte)0),
            tileSize: TileSize);
        ChunkGroundSampler ground = new();
        ground.Fill(world.Chunks.GetOrCreate(0, 0), world);
        ShoreBaker shore = new(ground, new ShoreEdgeFinder(ground));
        shore.Find(0, 0, TileSize, art: null);
        ChunkMeshBuilder builder = new();

        shore.Bake(builder, 15, 16, 15 * TileSize, 16 * TileSize, TileSize, art: null);

        (builder.VertexCount > 0).Should().Be(painted);
    }

    [Fact]
    public void Bake_CutCorner_TakesNoNeighboursLandIntoItsWater()
    {
        // A square of sand: the south east corner of tile (15, 15) is cut.
        ChunkWorld2D world = new(
            new BiomeGridGenerator((x, y) => x < 16 && y < 16 ? BiomeKind.BeachSand : BiomeKind.ShallowWater), tileSize: TileSize);
        ChunkGroundSampler ground = new();
        ground.Fill(world.Chunks.GetOrCreate(0, 0), world);
        ShoreBaker shore = new(ground, new ShoreEdgeFinder(ground));
        shore.Find(0, 0, TileSize, art: null);
        ChunkMeshBuilder builder = new();

        shore.IsCut(15, 15).Should().BeTrue();
        shore.Bake(builder, 15, 15, 15 * TileSize, 15 * TileSize, TileSize, art: null);

        float hypotenuse = 31 * TileSize;
        builder.Vertices.ToArray().Where(v => v.Kind == TerrainShader.Ground)
            .Should().OnlyContain(v => v.Position.X + v.Position.Y <= hypotenuse + (5 * ArtPixels.Size));
    }

    [Fact]
    public void Find_SeamsThatTurnCorners_LeaveABareTileBetweenClusters()
    {
        ChunkWorld2D world = new(
            new BiomeGridGenerator((x, y) => TerrainSurface.Hash(x / 2, y / 2, 7u) % 2 == 0 ? BiomeKind.LushPlains : BiomeKind.BeachSand),
            tileSize: TileSize);
        ChunkGroundSampler ground = new();
        ground.Fill(world.Chunks.GetOrCreate(0, 0), world);
        SeamEdges seams = new();
        seams.Find(ground, 0, 0, TileSize, art: null);
        List<(int Left, int Top, int Right, int Bottom)> covered = [];

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                foreach (SeamEdge seam in seams.Of(lx, ly, out _))
                {
                    if (seam.Cluster)
                    {
                        covered.Add((lx, ly, seam.Edge.Upright ? lx + 1 : lx, seam.Edge.Upright ? ly : ly + 1));
                    }
                }
            }
        }

        covered.Should().HaveCountGreaterThan(20);
        for (int i = 0; i < covered.Count; i++)
        {
            for (int j = i + 1; j < covered.Count; j++)
            {
                (int left, int top, int right, int bottom) = covered[i];
                (int otherLeft, int otherTop, int otherRight, int otherBottom) = covered[j];
                int across = Math.Max(0, Math.Max(otherLeft - right, left - otherRight));
                int down = Math.Max(0, Math.Max(otherTop - bottom, top - otherBottom));
                Math.Max(across, down).Should().BeGreaterThanOrEqualTo(2, $"{covered[i]} and {covered[j]}");
            }
        }
    }

    [Fact]
    public void Bake_SeamAcrossAChunkBorder_TakesTheColourTheOtherChunkDraws()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.LushPlains : BiomeKind.BeachSand;
        GroundVertex[] giving = Bake(Biomes, 0)[..GroundVertices];
        GroundVertex[] receiving = Triangles(Biomes, 1)[GroundIndices..];

        for (int ly = 1; ly < Chunk2D.Size - 1; ly++)
        {
            float y = ly * TileSize;
            uint top = giving.First(v => v.Position.X == Border && v.Position.Y == y).Color;
            uint bottom = giving.First(v => v.Position.X == Border && v.Position.Y == y + TileSize).Color;

            // Every piece of the grass that runs over into the sand, within this tile, is one of the grass's colours there.
            foreach (GroundVertex vertex in receiving.Where(v => v.Position.Y > y && v.Position.Y < y + TileSize && v.Position.X == ArtPixels.Snap(Border)))
            {
                for (int shift = 0; shift < 24; shift += 8)
                {
                    int here = (int)(vertex.Color >> shift) & 255;
                    int a = (int)(top >> shift) & 255;
                    int b = (int)(bottom >> shift) & 255;
                    here.Should().BeInRange(Math.Min(a, b) - 2, Math.Max(a, b) + 2, $"row {ly}");
                }
            }
        }
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    public void Bake_CavernRock_IsOneSheetOnlyWithNoOpeningWithinTwoTiles(int beyond, bool sheet)
    {
        ChunkWorld2D world = new(
            new BiomeGridGenerator((_, _) => BiomeKind.Cavern, solidAt: (x, y) => !(x == Chunk2D.Size - 1 + beyond && y == 8)),
            tileSize: TileSize);
        ChunkMeshBuilder builder = new();

        new ChunkGeometryBaker().Bake(builder, world.Chunks.GetOrCreate(0, 0), world, art: null);

        (builder.VertexCount == 4).Should().Be(sheet);
    }

    [Fact]
    public void Layout_StonesOfAnySide_EndWithTheSide()
    {
        Span<ShoreStone> stones = stackalloc ShoreStone[ShoreStones.Most];
        GroundEdge edge = new(0f, TileSize, 0f, 0f, 1, false);
        int most = 0;
        for (uint seed = 0; seed < 2000; seed++)
        {
            int count = ShoreStones.Layout(in edge, seed, stones);
            most = Math.Max(most, count);
            for (int i = 0; i < count; i++)
            {
                stones[i].Along.Should().BeGreaterThanOrEqualTo(1);
                (stones[i].Along + stones[i].Width + 1).Should().BeLessThanOrEqualTo((int)edge.Pixels);
            }
        }

        most.Should().Be(ShoreStones.Most);
    }

    [Fact]
    public void Bake_ShoreByDeepWater_NeverPushesLandOutOverIt()
    {
        static BiomeKind Biomes(int x, int y) => x < Chunk2D.Size ? BiomeKind.DeepOcean : BiomeKind.RedMesa;
        static BiomeKind Mirrored(int x, int y) => x < Chunk2D.Size ? BiomeKind.RedMesa : BiomeKind.DeepOcean;

        Bake(Biomes, 0)[GroundVertices..].Should().NotContain(v => v.Kind == TerrainShader.Ground && v.Position.X < Border - 0.01f);
        Bake(Mirrored, 1)[GroundVertices..].Should().NotContain(v => v.Kind == TerrainShader.Ground && v.Position.X > Border + 1f);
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
    public void Bake_OneTileIslet_SharesTheTilesFoamAmongItsCuts()
    {
        ChunkWorld2D world = new(new BiomeGridGenerator((x, y) => x == 8 && y == 8 ? BiomeKind.BeachSand : BiomeKind.ShallowWater), tileSize: TileSize);
        ChunkGeometryBaker baker = new();

        baker.Bake(new ChunkMeshBuilder(), world.Chunks.GetOrCreate(0, 0), world, art: null);

        List<ChunkTerrainRenderer.ShoreSpot> cuts = [.. baker.ShoreSpots.Where(s => s.Centre.X is > 8 * TileSize and < 9 * TileSize && s.Centre.Y is > 8 * TileSize and < 9 * TileSize)];
        cuts.Should().HaveCount(4);
        cuts.Sum(s => s.Shore.Rects).Should().Be(ShoreFoamSpots.RectsPerTile);
    }

    [Fact]
    public void Layout_AnySeed_MakesDashesWithUnevenGaps()
    {
        Span<(int From, int Length)> dashes = stackalloc (int, int)[ShoreFoamRenderer.Dashes];
        HashSet<int> lengths = [];
        const int Stretch = 43;
        for (uint seed = 0; seed < 500; seed++)
        {
            int count = ShoreFoamRenderer.Layout(seed, Stretch, dashes);

            count.Should().BeGreaterThan(2);
            List<int> gaps = [];
            for (int i = 0; i < count; i++)
            {
                (int from, int length) = dashes[i];
                length.Should().BeInRange(2, 8);
                from.Should().BeGreaterThanOrEqualTo(0);
                (from + length).Should().BeLessThanOrEqualTo(Stretch);
                lengths.Add(length);
                if (i > 0)
                {
                    gaps.Add(from - (dashes[i - 1].From + dashes[i - 1].Length));
                }
            }

            gaps.Should().OnlyContain(g => g >= 2);
            gaps.Zip(gaps.Skip(1)).Should().OnlyContain(pair => pair.First != pair.Second);
        }

        lengths.Should().HaveCount(7);
    }

    [Fact]
    public void Bake_SeamsWithoutDetail_AreSmallerMeshes()
    {
        ChunkWorld2D world = new(new BiomeGridGenerator((x, _) => x < 16 ? BiomeKind.LushPlains : BiomeKind.BeachSand), tileSize: TileSize);
        ChunkMeshBuilder all = new();
        ChunkMeshBuilder fewer = new();

        new ChunkGeometryBaker().Bake(all, world.Chunks.GetOrCreate(0, 0), world, art: null);
        new ChunkGeometryBaker { DrawsSeamDetail = false }.Bake(fewer, world.Chunks.GetOrCreate(0, 0), world, art: null);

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
            IEnumerable<CompiledVectorShape> shapes = biomeArt!.Details.Variants.SelectMany(v => v)
                .Concat(biomeArt.Ground.DecalLayers.SelectMany(l => l.Variants).SelectMany(v => v.Shapes));
            shapes.Should().NotContain(s => s.Kind == VectorShapeKind.Ring, $"a ring on {biome} reads as interface");
        }
    }

    [Fact]
    public void StampTileShapes_BendingGrass_MovesItsTipsAndKeepsItsFeet()
    {
        LoadArt().TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? plains).Should().BeTrue();
        BiomeDecalVariant tuft = plains!.Ground.DecalLayers.Single(l => l.Id == "grass").Variants[0];
        ChunkMeshBuilder builder = new();

        VectorMeshBaker.StampTileShapes(builder, tuft.Shapes, 0f, 0f, TileSize);

        GroundVertex[] vertices = builder.Vertices.ToArray();
        float foot = vertices.Max(v => v.Position.Y);
        vertices.Where(v => v.Position.Y >= foot - 0.5f).Should().OnlyContain(v => v.Kind == 0f);
        vertices.Where(v => v.Position.Y < foot - 3f).Should().NotBeEmpty().And.OnlyContain(v => v.Kind == 1f);
    }

    [Fact]
    public void BiomeArt_ClusteredLayers_NameAField()
    {
        LoadArt().TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? plains).Should().BeTrue();

        plains!.Ground.DecalLayers.Single(l => l.Id == "grass").Field.Should().Be(BiomeDecalField.Flora);
        plains.Ground.DecalLayers.Single(l => l.Id == "flowers").Field.Should().Be(BiomeDecalField.Flora);
    }

    // The line at an art pixel as the bake asks for it, on an edge without corners or deep water.
    private static int Line(int pixelX, int pixelY)
    {
        float perp = (pixelY + 0.5f) * ArtPixels.Size;
        GroundEdge edge = new((pixelX - 64) * ArtPixels.Size, (pixelX + 64) * ArtPixels.Size, perp, perp, 1, false);
        return ShoreLine.At(in edge, pixelX, new ShoreCorners(0, 0, -ShoreLine.Bound, -ShoreLine.Bound));
    }

    // The lowest point any narrow triangle of a mark reaches in a column.
    private static float Lowest(GroundVertex[] vertices, float x, float mark)
    {
        float lowest = float.MinValue;
        for (int i = 0; i + 2 < vertices.Length; i += 3)
        {
            Vector2 a = vertices[i].Position;
            Vector2 b = vertices[i + 1].Position;
            Vector2 c = vertices[i + 2].Position;
            float left = MathF.Min(a.X, MathF.Min(b.X, c.X));
            float right = MathF.Max(a.X, MathF.Max(b.X, c.X));

            // Strips are a few columns wide; a whole cell of water is the ground, not the coast.
            if (vertices[i].Kind == mark && x > left && x < right && right - left < TileSize / 2)
            {
                lowest = MathF.Max(lowest, MathF.Max(a.Y, MathF.Max(b.Y, c.Y)));
            }
        }

        return lowest;
    }

    // The extent of each triangle that covers a height.
    private static IEnumerable<(float Left, float Right, float Mark)> QuadsAt(GroundVertex[] vertices, float y)
    {
        for (int i = 0; i + 2 < vertices.Length; i += 3)
        {
            Vector2 a = vertices[i].Position;
            Vector2 b = vertices[i + 1].Position;
            Vector2 c = vertices[i + 2].Position;
            if (y > MathF.Min(a.Y, MathF.Min(b.Y, c.Y)) && y < MathF.Max(a.Y, MathF.Max(b.Y, c.Y)))
            {
                yield return (MathF.Min(a.X, MathF.Min(b.X, c.X)), MathF.Max(a.X, MathF.Max(b.X, c.X)), vertices[i].Kind);
            }
        }
    }

    [Theory]
    [InlineData(BiomeKind.DuneDesert, BiomeKind.DuneDesert)]
    [InlineData(BiomeKind.BeachSand, BiomeKind.BeachSand)]
    [InlineData(BiomeKind.FrozenTundra, BiomeKind.FrozenTundra)]
    [InlineData(BiomeKind.AlpinePeaks, BiomeKind.AlpinePeaks)]
    public void Sand_and_snow_lie_over_the_edge_of_paving(BiomeKind land, BiomeKind drifts)
    {
        uint drift = (drifts is BiomeKind.DuneDesert or BiomeKind.BeachSand ? SunShadow.Shade(72) : FreshSnow.Light).PackedValue;

        PavedTile(land).Should().Contain(vertex => vertex.Color == drift);
        PavedTile(BiomeKind.LushPlains).Should().NotContain(vertex => vertex.Color == drift, "grass only leans over");
    }

    [Fact]
    public void Snow_over_green_is_lit_where_it_faces_the_light_and_shaded_where_it_faces_away()
    {
        static BiomeKind SnowWest(int x, int y) => x < 16 ? BiomeKind.FrozenTundra : BiomeKind.LushPlains;
        static BiomeKind SnowEast(int x, int y) => x < 16 ? BiomeKind.LushPlains : BiomeKind.FrozenTundra;
        uint shade = new ColorRgba(0x9A, 0xA6, 0xC8, 255).PackedValue;
        uint lit = FreshSnow.Light.PackedValue;

        GroundVertex[] facingEast = Bake(SnowWest, 0, detail: false);
        GroundVertex[] facingWest = Bake(SnowEast, 0, detail: false);

        facingEast.Should().Contain(vertex => vertex.Color == shade).And.NotContain(vertex => vertex.Color == lit);
        facingWest.Should().Contain(vertex => vertex.Color == lit).And.NotContain(vertex => vertex.Color == shade);
    }

    private static GroundVertex[] PavedTile(BiomeKind land)
    {
        ChunkWorld2D world = new(new BiomeGridGenerator((_, _) => land), tileSize: TileSize);
        world.Buildings.ForcePlaceStructure(8, 8, StructureKind.StoneFloor);
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker().Bake(builder, world.Chunks.GetOrCreate(0, 0), world, art: null);
        return builder.Vertices.ToArray();
    }

    private static GroundVertex[] Bake(Func<int, int, BiomeKind> biomeAt, int chunkX, bool detail = true)
    {
        ChunkWorld2D world = new(new BiomeGridGenerator(biomeAt), tileSize: TileSize);
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker { DrawsSeamDetail = detail }.Bake(builder, world.Chunks.GetOrCreate(chunkX, 0), world, art: null);
        return builder.Vertices.ToArray();
    }

    // The mesh as its triangles, three vertices each, without patches and plants.
    private static GroundVertex[] Triangles(Func<int, int, BiomeKind> biomeAt, int chunkX)
    {
        ChunkWorld2D world = new(new BiomeGridGenerator(biomeAt), tileSize: TileSize);
        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker { DrawsSeamDetail = false }.Bake(builder, world.Chunks.GetOrCreate(chunkX, 0), world, art: null);
        GroundVertex[] vertices = builder.Vertices.ToArray();
        return [.. builder.Indices.ToArray().Select(i => vertices[i])];
    }

    private static VectorArtLibrary LoadArt() =>
        VectorArtLibrary.LoadOrDefault() ?? throw new InvalidOperationException("resources/art must be available to the tests");

    private sealed class BiomeGridGenerator(
        Func<int, int, BiomeKind> biomeAt, Func<int, int, byte>? heightAt = null, Func<int, int, bool>? solidAt = null)
        : IWorldGenerator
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
            new(biomeAt(worldX, worldY), 0.5f, 0.5f, 0.5f, solidAt?.Invoke(worldX, worldY) ?? false, Variant: 0)
            {
                HeightLevel = heightAt?.Invoke(worldX, worldY) ?? 0,
            };

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => this.SampleTile(worldX, worldY);
    }
}
