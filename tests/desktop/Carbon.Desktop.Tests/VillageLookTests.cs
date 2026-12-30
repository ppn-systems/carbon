// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Houses have a front with windows within their quad budget, and paving is one piece across tiles (prompt 142).</summary>
public sealed class VillageLookTests : IDisposable
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => this._device.Dispose();

    [Theory]
    [InlineData(5, 5, 2)]
    [InlineData(9, 6, 4)]
    [InlineData(13, 8, 6)]
    public void Fronts_HouseWithDoorAndSign_PutNoWindowOverEither(int wide, int high, int doorColumn)
    {
        (Houses houses, _) = House(wide, high, doorColumn, smithy: true);

        ReadOnlySpan<HouseFrontLayout.Window> windows = houses.Fronts.WindowsOf(0);
        int sign = houses.Fronts.SignColumnOf(0);

        windows.IsEmpty.Should().BeFalse("a house this wide has windows");
        sign.Should().NotBe(int.MinValue).And.NotBe(10 + doorColumn);
        foreach (HouseFrontLayout.Window window in windows)
        {
            float left = window.X - 7f;
            float right = window.X + 7f;
            foreach (int column in new[] { 10 + doorColumn, sign })
            {
                (right <= column * Tile || left >= (column + 1) * Tile).Should()
                    .BeTrue($"the window at {window.X} keeps clear of the door and the sign (column {column})");
            }
        }
    }

    [Theory]
    [InlineData(5, 5, false)]
    [InlineData(9, 6, true)]
    [InlineData(12, 12, true)]
    [InlineData(14, 5, false)]
    [InlineData(40, 5, false)]
    [InlineData(14, 10, true)]
    [InlineData(19, 19, false)]
    [InlineData(19, 19, true)]
    public void Draw_VisibleHouse_StaysWithinItsQuadBudget(int wide, int high, bool stone)
    {
        (Houses houses, BuildingGrid grid) = House(wide, high, 2, smithy: true, stone ? StructureKind.StoneWall : StructureKind.WoodWall);
        using GeometryBatch batch = new(this._device);
        batch.Begin();

        RoofDrawing.DrawAll(houses, batch, grid, 40f * Tile, 40f * Tile, 1f, 0.8f, SunShadow.At(10f, 0f));

        int vertices = BatchContents.VertexCount(batch);
        vertices.Should().BeLessThanOrEqualTo(QuadBudget.PerHouse * 4).And.BeGreaterThan(400);
    }

    [Theory]
    [InlineData(StructureKind.WoodWall, false, false)]
    [InlineData(StructureKind.WoodWall, true, false)]
    [InlineData(StructureKind.StoneWall, true, true)]
    [InlineData(StructureKind.SandstoneWall, true, true)]
    public void Draw_IrregularHouseWarmedUp_StaysWithinItsQuadBudgetWithoutAllocating(StructureKind wall, bool snowed, bool notched)
    {
        // An L: a wide hall with a wing going north from its west end; or a large hall with a wing on its middle, a
        // notch at each side of it.
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        (int X, int Y)[] corners = notched
            ? [(15, 10), (23, 10), (23, 17), (28, 17), (28, 28), (10, 28), (10, 17), (15, 17), (15, 10)]
            : [(10, 10), (15, 10), (15, 15), (21, 15), (21, 20), (10, 20), (10, 10)];
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            while ((x, y) != corners[i + 1])
            {
                Place(grid, (x, y) == (13, notched ? 28 : 20) ? StructureKind.WoodDoor : wall, x, y);
                x += Math.Sign(corners[i + 1].X - x);
                y += Math.Sign(corners[i + 1].Y - y);
            }
        }

        Houses houses = new(Tile, snowed ? new Frozen() : new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * Tile, 40f * Tile));
        using GeometryBatch batch = new(this._device);
        SunShadow.State sun = SunShadow.At(10f, 0f);
        AllocationResult allocated = default;
        int vertices = 0;
        for (int frame = 0; frame < 60; frame++)
        {
            batch.Begin();
            AllocationWindow window = AllocationProbe.Start();
            RoofDrawing.DrawAll(houses, batch, grid, 40f * Tile, 40f * Tile, 1f, 0.8f, sun);
            allocated = window.Stop(1);
            vertices = BatchContents.VertexCount(batch);
            batch.End();
        }

        houses.Fronts.SpansOf(0).IsEmpty.Should().BeFalse("the L is a house");
        vertices.Should().BeLessThanOrEqualTo(QuadBudget.PerHouse * 4).And.BeGreaterThan(400);
#if !DEBUG
        allocated.Bytes.Should().Be(0, "drawing a house allocates nothing once warm ({0})", allocated);
#endif
    }

    private sealed class Frozen : ITileSource
    {
        public MapTile SampleTile(int worldX, int worldY) =>
            new(BiomeKind.FrozenTundra, 0f, 0f, 0f, IsSolid: false, Variant: 0);
    }

    [Fact]
    public void CollectLights_AtNight_MovesTheRoomGlowToAtMostThreeWindows()
    {
        (Houses houses, BuildingGrid grid) = House(13, 6, 6, smithy: false);
        Vector2 centre = new(16.5f * Tile, 13f * Tile);
        houses.Place.Follow(grid, centre, 0f);
        houses.Opacity.Follow(new RectangleF(centre.X - 11f, centre.Y - 29f, 22f, 36f), 0f, reduceMotion: true);
        List<PointLight> day = [];
        List<PointLight> night = [];

        houses.Lights.Collect(day, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile), 0f, night: 0.3f, steady: true);
        houses.Place.Follow(grid, new Vector2(centre.X, 25f * Tile), 0f);
        houses.Opacity.Follow(new RectangleF(centre.X - 11f, (25f * Tile) - 29f, 22f, 36f), 0f, reduceMotion: true);
        houses.Lights.Collect(night, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile), 0f, night: 0.4f, steady: true);

        day.Should().ContainSingle(l => Vector2.Distance(l.Position, centre) < 1f, "by day the room glows from its centre");
        night.Should().NotContain(l => Vector2.Distance(l.Position, centre) < 1f);
        night.Should().Contain(l => l.Radius == 56f);
        night.FindAll(l => l.Radius == 56f).Count.Should().BeLessThanOrEqualTo(HouseLights.MaxWindowLights);
    }

    [Fact]
    public void SlabAt_EveryCell_BelongsToOneSlabAcrossTilesAndChunks()
    {
        HashSet<(int, int)> sizes = [];
        for (int cy = -130; cy < 130; cy++)
        {
            for (int cx = -130; cx < 130; cx++)
            {
                PavingBaker.Slab slab = PavingBaker.SlabAt(cx, cy);
                _ = sizes.Add((slab.Width, slab.Height));
                cx.Should().BeInRange(slab.X, slab.X + slab.Width - 1);
                cy.Should().BeInRange(slab.Y, slab.Y + slab.Height - 1);

                // Its own cells agree on it, so the tiles and chunks that share it bake the same colour.
                PavingBaker.SlabAt(slab.X, slab.Y).Should().Be(slab);
                PavingBaker.SlabAt(slab.X + slab.Width - 1, slab.Y + slab.Height - 1).Should().Be(slab);
            }
        }

        sizes.Should().BeEquivalentTo([(1, 1), (2, 1), (2, 2)], "slabs are 16x16, 32x16 and 32x32 units");
    }

    [Theory]
    [InlineData(StructureKind.RoofPillar, true)]
    [InlineData(StructureKind.Stove, true)]
    [InlineData(StructureKind.RugLarge, false)]
    [InlineData(StructureKind.WallTorch, false)]
    [InlineData(StructureKind.FarmPlot, false)]
    [InlineData(StructureKind.WoodWall, false)]
    public void Stands_ThingOnTheFloor_GetsAContactShadeOnlyWhenItRisesFromIt(StructureKind kind, bool stands)
    {
        s_structures.TryGet(kind, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();

        StructureNeighbours.Stands(tile).Should().Be(stands);
    }

    [Fact]
    public void Fronts_ManyHouses_KeepAboutOneWindowInFiveDarkAndDarkOnesGiveNoLight()
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        for (int i = 0; i < 40; i++)
        {
            Walls(grid, 10 + (i % 8 * 12), 10 + (i / 8 * 8), 9, 5, doorColumn: 4);
        }

        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 120f * Tile, 60f * Tile));
        List<PointLight> lights = [];
        int windows = 0;
        int dark = 0;
        for (int room = 0; room < 40; room++)
        {
            foreach (HouseFrontLayout.Window window in houses.Fronts.WindowsOf(room))
            {
                windows++;
                dark += window.Dark ? 1 : 0;
            }

            _ = houses.Lights.AddWindowLights(lights, room, budget: 100);
        }

        (dark / (float)windows).Should().BeInRange(0.1f, 0.3f);
        lights.Should().HaveCount(windows - dark);
    }

    [Fact]
    public void Fronts_HousesSharingAWall_ShareNoColumn()
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        Walls(grid, 10, 10, 7, 5, doorColumn: 3);
        Walls(grid, 16, 10, 7, 5, doorColumn: 3);
        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile));

        HashSet<int> columns = [];
        foreach (HouseFrontLayout.Span span in houses.Fronts.AllSpans)
        {
            for (int column = span.X0; column < span.X1; column++)
            {
                columns.Add(column).Should().BeTrue($"column {column} belongs to one front only");
            }
        }

        columns.Should().HaveCount(13);
    }

    // A house of `wide` x `high` wall tiles from tile (10, 10), its door in the south wall.
    private static (Houses Houses, BuildingGrid Grid) House(
        int wide, int high, int doorColumn, bool smithy, StructureKind wall = StructureKind.WoodWall)
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        Walls(grid, 10, 10, wide, high, doorColumn, wall);

        if (smithy)
        {
            Place(grid, StructureKind.Stove, 11, 11);
            Place(grid, StructureKind.ForgeAnvil, 12, 11);
        }

        Houses houses = new(Tile, new ProceduralWorldGenerator(1337UL));
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * Tile, 40f * Tile));
        return (houses, grid);
    }

    private static void Walls(BuildingGrid grid, int left, int top, int wide, int high, int doorColumn, StructureKind wall = StructureKind.WoodWall)
    {
        for (int y = top; y < top + high; y++)
        {
            for (int x = left; x < left + wide; x++)
            {
                if (x == left || x == left + wide - 1 || y == top || y == top + high - 1)
                {
                    Place(grid, y == top + high - 1 && x == left + doorColumn ? StructureKind.WoodDoor : wall, x, y);
                }
            }
        }
    }

    private static void Place(BuildingGrid grid, StructureKind type, int x, int y)
    {
        s_structures.TryGet(type, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();
        grid.PlaceStructure(x, y, in tile);
    }
}
