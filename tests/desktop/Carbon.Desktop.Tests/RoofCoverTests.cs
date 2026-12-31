// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

// What a roof that shows does to what lies under it, on an L-shaped house: a wing going north from the west end of a wide
// hall, floor x 11..14 in the wing and 11..20 in the hall, which starts at row 16.
public sealed class RoofCoverTests
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    [Theory]
    [InlineData(12, 15)] // just south of where the roof's runs change
    [InlineData(18, 17)]
    [InlineData(12, 11)]
    public void SortY_FigureOnAFloorOfAClosedHouse_IsBeforeEveryLayerOfItsRoof(int x, int y)
    {
        (Houses houses, BuildingGrid grid) = House((13, 20));
        Step(houses, grid, Centre(16, 25));
        List<HouseLayer> layers = [];
        houses.Renderer.CollectLayers(layers, new ViewBounds(0f, 0f, 40f * Tile, 40f * Tile));
        Vector2 at = Centre(x, y);

        float sortY = houses.Cover.SortY(at, at.Y + 7f);

        layers.Where(l => l.IsRoof).Select(l => l.FootY).Distinct().Should().HaveCountGreaterThan(1, "the L has two foot lines");
        sortY.Should().BeLessThan(layers.Min(l => l.FootY));
        houses.Cover.SortY(at + new Vector2(0f, 1f), at.Y + 8f).Should().BeGreaterThan(sortY, "figures inside keep their order");
    }

    [Fact]
    public void SortY_FigureOutsideOrInAnOpenHouse_KeepsItsFootLine()
    {
        (Houses houses, BuildingGrid grid) = House((13, 20));
        Step(houses, grid, Centre(16, 25));
        Vector2 inTheNotch = Centre(17, 13);

        houses.Cover.SortY(inTheNotch, 100f).Should().Be(100f, "the notch of the L is outdoors");
        houses.Cover.Hides(inTheNotch).Should().BeFalse();
        houses.Cover.Hides(Centre(12, 15)).Should().BeTrue();

        Step(houses, grid, Centre(12, 17));

        houses.Cover.SortY(Centre(12, 15), 100f).Should().Be(100f, "the hero's own house is open");
        houses.Cover.Hides(Centre(12, 15)).Should().BeFalse();
    }

    [Theory]
    [InlineData(15, 12, 1, 0)] // the wing's east wall, west of the house's east side
    [InlineData(18, 15, 0, -1)] // the hall's north wall, south of the house's north side
    public void CollectLights_DoorInAnInnerWallOfAnL_SpillsOutOfIt(int doorX, int doorY, int dx, int dy)
    {
        (Houses houses, BuildingGrid grid) = House((doorX, doorY));
        Step(houses, grid, Centre(16, 25));
        List<PointLight> lights = [];

        houses.Lights.Collect(lights, new ViewBounds(0f, 0f, 40f * Tile, 40f * Tile), 0f, night: 0f, steady: true);

        lights.Should().ContainSingle(l => l.Radius == 44f)
            .Which.Position.Should().Be(Centre(doorX, doorY) + (new Vector2(dx, dy) * Tile * 1.6f));
    }

    [Fact]
    public void ActCells_UnderARoofThatShows_AreNotDrawn()
    {
        (Houses houses, BuildingGrid grid) = House((13, 20));
        Step(houses, grid, Centre(16, 25));
        using GeometryCapture capture = new();
        ActCells cells = new();
        cells.Burst(PlayerAct.Pluck, Centre(13, 17), Vector2.UnitY, new ColorRgba(1, 2, 3), new ColorRgba(4, 5, 6));

        IReadOnlyList<VertexColor> open = capture.Draw(b => cells.Draw(b));
        IReadOnlyList<VertexColor> covered = capture.Draw(b => cells.Draw(b, houses.Cover));

        open.Should().NotBeEmpty();
        covered.Should().BeEmpty();
    }

    // The roof rows north of a front are sized with that front counted, so the order the layers are drawn in does not change
    // what is drawn.
    [Fact]
    public void DrawLayer_RoofBeforeAFrontOfItsRoom_TakesTheQuadsItTakesAfterIt()
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        Walls(grid, [(10, 10), (28, 10), (28, 28), (15, 28), (15, 24), (10, 24)], (19, 28));
        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 60f * Tile, 40f * Tile));
        Step(houses, grid, Centre(40, 40));
        List<HouseLayer> layers = [];
        houses.Renderer.CollectLayers(layers, new ViewBounds(0f, 0f, 60f * Tile, 40f * Tile));
        using GeometryCapture capture = new();

        int Drawn(IEnumerable<HouseLayer> order) => capture.Draw(batch =>
        {
            houses.Renderer.CollectLayers([], new ViewBounds(0f, 0f, 60f * Tile, 40f * Tile));
            foreach (HouseLayer layer in order)
            {
                houses.Renderer.DrawLayer(batch, grid, in layer, 0f, 1f, SunShadow.At(10f, 0f), wind: default);
            }
        }).Count;

        int sorted = Drawn(layers.OrderBy(l => l.FootY));
        int frontsFirst = Drawn(layers.OrderBy(l => l.IsRoof).ThenBy(l => l.FootY));

        layers.Where(l => !l.IsRoof).Should().HaveCountGreaterThan(1, "the hall has a front on two rows");
        sorted.Should().Be(frontsFirst);
    }

    private static (Houses Houses, BuildingGrid Grid) House((int X, int Y) door)
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        Walls(grid, [(10, 10), (15, 10), (15, 15), (21, 15), (21, 20), (10, 20)], door);
        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * Tile, 40f * Tile));
        return (houses, grid);
    }

    // The walls along a closed outline of corner tiles, with one door.
    private static void Walls(BuildingGrid grid, (int X, int Y)[] corners, (int X, int Y) door)
    {
        for (int i = 0; i < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            (int toX, int toY) = corners[(i + 1) % corners.Length];
            while ((x, y) != (toX, toY))
            {
                s_structures.TryGet((x, y) == door ? StructureKind.WoodDoor : StructureKind.WoodWall, out StructureDefinition definition)
                    .Should().BeTrue();
                StructureTile tile = definition.CreateTile();
                grid.PlaceStructure(x, y, in tile);
                x += Math.Sign(toX - x);
                y += Math.Sign(toY - y);
            }
        }
    }

    private static void Step(Houses houses, BuildingGrid grid, Vector2 hero)
    {
        houses.Place.Follow(grid, hero, 0f);
        houses.Opacity.Follow(new RectangleF(hero.X - 11f, hero.Y - 29f, 22f, 36f), 0f, reduceMotion: true);
    }

    private static Vector2 Centre(int x, int y) => new((x + 0.5f) * Tile, (y + 0.5f) * Tile);
}
