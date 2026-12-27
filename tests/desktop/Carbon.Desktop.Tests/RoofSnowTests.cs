// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a roof is made of follows its walls; whether snow lies on it follows the ground under the house.</summary>
public sealed class RoofSnowTests
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();
    private static readonly uint s_snow = new ColorRgba(232, 238, 248).PackedValue;
    private static readonly uint s_shade = new ColorRgba(196, 206, 228).PackedValue;

    public static TheoryData<StructureKind, BiomeKind, bool> Houses() => new()
    {
        { StructureKind.StoneWall, BiomeKind.LushPlains, false },
        { StructureKind.StoneWall, BiomeKind.MistySwamp, false },
        { StructureKind.StoneWall, BiomeKind.DuneDesert, false },
        { StructureKind.StoneWall, BiomeKind.FrozenTundra, true },
        { StructureKind.WoodWall, BiomeKind.FrozenTundra, true },
        { StructureKind.WoodWall, BiomeKind.AlpinePeaks, true },
        { StructureKind.MetalWall, BiomeKind.AlpinePeaks, true },
        { StructureKind.SandstoneWall, BiomeKind.FrozenTundra, true },
        { StructureKind.SandstoneWall, BiomeKind.DuneDesert, false },
        { StructureKind.WoodWall, BiomeKind.LushPlains, false },
    };

    [Theory]
    [MemberData(nameof(Houses))]
    public void Draw_House_CarriesSnowOnlyOnColdGround(StructureKind wall, BiomeKind ground, bool snowed)
    {
        using GeometryCapture capture = new();
        IReadOnlyList<VertexColor> vertices = capture.Draw(batch => Draw(batch, wall, new Ground(ground), lShaped: false));

        vertices.Any(v => v.Color == s_snow).Should().Be(snowed);
    }

    [Theory]
    [InlineData(BiomeKind.LushPlains, false)]
    [InlineData(BiomeKind.FrozenTundra, true)]
    public void Draw_IrregularHouse_CarriesSnowOnlyOnColdGround(BiomeKind ground, bool snowed)
    {
        using GeometryCapture capture = new();
        IReadOnlyList<VertexColor> vertices = capture.Draw(batch => Draw(batch, StructureKind.WoodWall, new Ground(ground), lShaped: true));

        vertices.Any(v => v.Color == s_snow).Should().Be(snowed);
    }

    [Theory]
    [InlineData(StructureKind.WoodWall, false)]
    [InlineData(StructureKind.StoneWall, true)]
    public void Snow_has_no_straight_lower_edge_over_the_whole_roof(StructureKind wall, bool lShaped)
    {
        using GeometryCapture capture = new();
        IReadOnlyList<VertexColor> vertices = capture.Draw(batch => Draw(batch, wall, new Ground(BiomeKind.FrozenTundra), lShaped));

        // The lowest snow over every third world unit across the roof.
        Dictionary<int, float> lowest = [];
        for (int i = 0; i + 3 < vertices.Count; i += 4)
        {
            VertexColor[] quad = [vertices[i], vertices[i + 1], vertices[i + 2], vertices[i + 3]];
            if (quad[0].Color != s_snow && quad[0].Color != s_shade)
            {
                continue;
            }

            float bottom = quad.Max(v => v.Position.Y);
            for (int x = (int)quad.Min(v => v.Position.X) / 3; x * 3 < quad.Max(v => v.Position.X); x++)
            {
                lowest[x] = System.MathF.Max(bottom, lowest.GetValueOrDefault(x, float.MinValue));
            }
        }

        lowest.Should().NotBeEmpty();
        int level = lowest.Values.GroupBy(y => y).Max(g => g.Count());
        level.Should().BeLessThan(lowest.Count / 2, "the snow ends in broken steps");
    }

    [Fact]
    public void Draw_House_AsksTheGroundInTheMiddleOfIt()
    {
        // The house spans tiles 10..16 x 10..15: only the ground in its middle is cold.
        Ground ground = new(BiomeKind.LushPlains) { Middle = (13, 12, BiomeKind.FrozenTundra) };
        using GeometryCapture capture = new();

        IReadOnlyList<VertexColor> vertices = capture.Draw(batch => Draw(batch, StructureKind.WoodWall, ground, lShaped: false));

        vertices.Any(v => v.Color == s_snow).Should().BeTrue();
    }

    private static void Draw(Carbon.Graphics.Batching.Geometry.GeometryBatch batch, StructureKind wall, ITileSource ground, bool lShaped)
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        (int X, int Y)[] corners = lShaped
            ? [(10, 10), (13, 10), (13, 13), (16, 13), (16, 16), (10, 16), (10, 10)]
            : [(10, 10), (16, 10), (16, 15), (10, 15), (10, 10)];
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            while ((x, y) != corners[i + 1])
            {
                s_structures.TryGet(wall, out StructureDefinition definition).Should().BeTrue();
                StructureTile tile = definition.CreateTile();
                grid.PlaceStructure(x, y, in tile);
                x += System.Math.Sign(corners[i + 1].X - x);
                y += System.Math.Sign(corners[i + 1].Y - y);
            }
        }

        Houses houses = new(Tile, ground);
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 30f * Tile, 30f * Tile));
        RoofDrawing.DrawAll(houses, batch, grid, 30f * Tile, 30f * Tile, 1f, 0f, SunShadow.At(10f, 0f));
    }

    private sealed class Ground(BiomeKind biome) : ITileSource
    {
        public (int X, int Y, BiomeKind Biome)? Middle { get; init; }

        public MapTile SampleTile(int worldX, int worldY) => new(
            this.Middle is { } middle && middle.X == worldX && middle.Y == worldY ? middle.Biome : biome,
            0f, 0f, 0f, IsSolid: false, Variant: 0);
    }
}
