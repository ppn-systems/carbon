// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The layout of a roof: the runs of an irregular one, the share of a house's quads and the size of a shingle.</summary>
public sealed class RoofLayoutTests
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    // An L: the north-west corner is missing, so three rows are five tiles wide and four rows are nine.
    private static readonly (int X, int Y)[] s_corners = [(14, 10), (18, 10), (18, 16), (10, 16), (10, 13), (14, 13), (14, 10)];

    [Fact]
    public void AddRoom_IrregularRoom_CoversEveryTileOnceWithEqualRowsJoined()
    {
        BuildingGrid grid = NewGrid();
        Walls(grid, s_corners);
        HousesInView houses = new(Tile);
        new RoomFinder().Find(grid, new TileBounds(0, 0, 40, 30), houses);
        IrregularRoofLayout layout = new(Tile);

        RoofRoom room = houses.Room(0);
        layout.AddRoom(grid, in room, houses.FloorOf(0), ReadOnlySpan<HouseFrontLayout.Span>.Empty);

        layout.RunsOf(0).ToArray().Should().Equal(new RoofRun(14, 19, 10, 3, false), new RoofRun(10, 19, 13, 4, false));
    }

    [Theory]
    [InlineData(1, 20, 20, 500)]
    [InlineData(2, 30, 40, 312)]
    [InlineData(2, 10, 40, 187)]
    [InlineData(3, 1, 3, 166)]
    public void Share_RoomsOfAHouse_GetHalfTheBudgetEvenlyAndHalfByFloor(int rooms, int roomTiles, int houseTiles, int quads) =>
        QuadBudget.Share(rooms, roomTiles, houseTiles).Should().Be(quads);

    [Theory]
    [InlineData(10_000f, 60f, 500, true, 6f, 8f)]
    [InlineData(10_000f, 600f, 50, false, 12f, 16f)]
    [InlineData(10_000f, 60f, 30, true, 15f, 19f)]
    [InlineData(10_000f, 600f, 0, false, 37f, 49f)]
    public void Fit_Roof_TakesTheSmallestShingleTheBudgetPaysFor(float area, float height, int budget, bool joints, float row, float width) =>
        ShingleSize.Fit(area, height, budget, joints, linesPerRow: 1).Should().Be(new ShingleSize(row, width));

    // A room whose every tile is marked "no roof" has no run: nothing to draw, and the next room is drawn as ever.
    [Fact]
    public void Draw_SnowedIrregularRoomWithoutAnyRoofedTile_DrawsTheOtherRoomsOnly()
    {
        BuildingGrid grid = NewGrid();
        Walls(grid, s_corners);
        for (int y = 10; y <= 16; y++)
        {
            for (int x = 10; x <= 18; x++)
            {
                _ = grid.SetNoRoof(x, y, true);
            }
        }

        Walls(grid, [(34, 10), (38, 10), (38, 16), (30, 16), (30, 13), (34, 13), (34, 10)]);
        Houses houses = new(Tile, new Tundra());
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 48f * Tile, 30f * Tile));
        houses.InView.RoomCount.Should().Be(2);
        using GeometryCapture capture = new();

        Action draw = () => capture.Draw(batch => RoofDrawing.DrawAll(
            houses, batch, grid, 48f * Tile, 30f * Tile, 1f, 0f, SunShadow.At(10f, 0f)));

        draw.Should().NotThrow();
    }

    private static BuildingGrid NewGrid() => new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;

    private static void Walls(BuildingGrid grid, (int X, int Y)[] corners)
    {
        s_structures.TryGet(StructureKind.WoodWall, out StructureDefinition definition).Should().BeTrue();
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            while ((x, y) != corners[i + 1])
            {
                StructureTile tile = definition.CreateTile();
                grid.PlaceStructure(x, y, in tile);
                x += Math.Sign(corners[i + 1].X - x);
                y += Math.Sign(corners[i + 1].Y - y);
            }
        }
    }

    private sealed class Tundra : ITileSource
    {
        public MapTile SampleTile(int worldX, int worldY) => new(BiomeKind.FrozenTundra, 0f, 0f, 0f, IsSolid: false, Variant: 0);
    }
}
