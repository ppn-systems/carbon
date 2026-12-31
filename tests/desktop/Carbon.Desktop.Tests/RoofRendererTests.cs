// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

// Cutaway roofs (ADR-027 revision 3): the whole roof of the building the player stands in is cut away, and roofs
// near the player fade, so interiors show from inside and from the doorstep.
public sealed class RoofRendererTests
{
    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    // A two-room house: west room interior x 11..13, east room x 15..17, rows 11..13, sharing the wall at x 14 with a door
    // in it at (14, 12) and the front door at (12, 14). A one-room house stands three tiles further east (x 22..24).
    [Fact]
    public void RoofAlphaAt_PlayerInOneRoom_CutsAwayTheRoofOfTheOtherRoomToo()
    {
        (Houses houses, float tile) = NewVillage();

        Vector2 inWestRoom = Centre(12, 12, tile);

        AlphaAt(houses, 12, 12, inWestRoom).Should().Be(0f, "the player's own room is open");
        AlphaAt(houses, 16, 12, inWestRoom).Should().Be(0f, "the room behind the interior door belongs to the same building");
    }

    [Fact]
    public void RoofAlphaAt_PlayerInOneBuilding_KeepsTheNeighbourRoofed()
    {
        (Houses houses, float tile) = NewVillage();

        float neighbour = AlphaAt(houses, 23, 12, Centre(12, 12, tile));

        neighbour.Should().BeGreaterThan(0f, "only the player's own building is cut away");
    }

    [Fact]
    public void A_roof_is_opaque_from_the_street()
    {
        (Houses houses, float tile) = NewVillage();

        AlphaAt(houses, 12, 12, Centre(12, 16, tile)).Should().Be(1f, "the street shows no furniture");
        AlphaAt(houses, 12, 12, Centre(12, 15, tile)).Should().Be(1f, "a hero before the front is drawn over the house, not under it");
        AlphaAt(houses, 12, 12, Centre(8, 12, tile)).Should().Be(1f, "beside the house nothing covers the hero");
    }

    [Fact]
    public void A_roof_over_the_hero_shows_him_at_35_percent()
    {
        (Houses houses, float tile) = NewVillage();

        float north = AlphaAt(houses, 12, 12, new Vector2(12.5f * tile, (10f * tile) - 8f));

        north.Should().Be(RoofOpacity.OverHero, "the roof reaches up over a hero behind the house");
        AlphaAt(houses, 23, 12, new Vector2(12.5f * tile, (10f * tile) - 8f)).Should().Be(1f, "the neighbour's roof covers nothing of him");
    }

    [Fact]
    public void Follow_TheRoofGoesThereInItsTime_AndJumpsWithReducedMotion()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid();
        Vector2 street = Centre(12, 17, tile);
        Vector2 inside = Centre(12, 12, tile);
        Step(houses, grid, street, RoofFade.Seconds, reduceMotion: false);

        Step(houses, grid, inside, RoofFade.Seconds * 0.5f, reduceMotion: false);
        houses.Opacity.OfTile(12, 12).Should().BeInRange(0.4f, 0.6f, "half the time gone, half the way");
        Step(houses, grid, inside, RoofFade.Seconds * 0.5f, reduceMotion: false);
        houses.Opacity.OfTile(12, 12).Should().Be(0f);

        Step(houses, grid, street, 0f, reduceMotion: true);
        houses.Opacity.OfTile(12, 12).Should().Be(1f);
    }

    [Fact]
    public void No_light_of_a_room_passes_a_closed_roof()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid(smithy: true);
        Step(houses, grid, Centre(12, 17, tile), 0f, reduceMotion: true);
        List<PointLight> closed = [];

        houses.Lights.Collect(closed, new ViewBounds(0f, 0f, 40f * tile, 30f * tile), 0f, night: 0f, steady: true);

        closed.Should().OnlyContain(l => l.Radius == 72f || l.Radius == 44f, "only doors shine through a closed house by day");

        Step(houses, grid, Centre(23, 12, tile), 0f, reduceMotion: true);
        List<PointLight> open = [];
        houses.Lights.Collect(open, new ViewBounds(0f, 0f, 40f * tile, 30f * tile), 0f, night: 0f, steady: true);
        open.Should().Contain(l => l.Radius > 100f, "the forge of the house the hero stands in burns");
    }

    [Fact]
    public void A_villager_before_a_front_is_drawn_over_it()
    {
        (Houses houses, float tile) = NewVillage();
        List<HouseLayer> layers = [];

        houses.Renderer.CollectLayers(layers, new ViewBounds(0f, 0f, 40f * tile, 30f * tile));

        float justSouth = (15f * tile) + 2f;
        float behind = (10f * tile) - 4f;
        layers.Should().Contain(l => !l.IsRoof).And.Contain(l => l.IsRoof);
        layers.Should().OnlyContain(l => l.FootY < justSouth, "who stands south of the front is drawn over front and roof");
        layers.Should().OnlyContain(l => l.FootY > behind, "who stands behind the house is drawn under it");
        layers.Where(l => !l.IsRoof).Should().OnlyContain(
            front => layers.Any(roof => roof.IsRoof && roof.Room == front.Room && roof.FootY > front.FootY),
            "a front lies under its roof");
    }

    [Fact]
    public void The_yard_seen_from_inside_is_dim_and_not_black()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid();
        houses.Place.Follow(grid, Centre(12, 12, tile), 1f);
        using GeometryCapture capture = new();
        RectangleF view = new(0f, 0f, 40f * tile, 30f * tile);

        IReadOnlyList<VertexColor> drawn = capture.Draw(batch => houses.Mask.Draw(batch, grid, 1f, in view, stepped: true));
        IReadOnlyList<VertexColor> low = capture.Draw(batch => houses.Mask.Draw(batch, grid, 1f, in view, stepped: false));

        static uint Dusk(byte alpha) => new ColorRgba(0x0F, 0x17, 0x2A, alpha).PackedValue;
        drawn.Select(v => v.Color).Distinct().Should().BeEquivalentTo([Dusk(142), Dusk(150)]);
        low.Select(v => v.Color).Distinct().Should().Equal(Dusk(150));
        (142f / 150f).Should().BeGreaterThan(0.9f, "no bright edge round the house: at most a tenth lighter");
        drawn.Count.Should().BeLessThanOrEqualTo(1200);
    }

    // Village lights at night (ADR-041): every room glows softly, light spills out of front doors, and a smithy's stove
    // burns as a forge fire.
    [Fact]
    public void CollectLights_RoomsInView_GlowAndSpillLightOutOfTheFrontDoor()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid();
        Step(houses, grid, Centre(23, 12, tile), 0f, reduceMotion: true);
        List<PointLight> lights = new();

        houses.Lights.Collect(lights, new ViewBounds(0f, 0f, 40f * tile, 30f * tile), 0f, night: 0f, steady: true);

        Vector2 eastRoom = Centre(23, 12, tile);
        lights.Should().Contain(l => Vector2.Distance(l.Position, eastRoom) < tile, "the east house's room glows from its centre");
        Vector2 frontDoor = Centre(23, 14, tile);
        lights.Should().Contain(
            l => Vector2.Distance(l.Position, frontDoor) < tile && l.Position.Y > frontDoor.Y,
            "the front door spills light outward, south of the door");
    }

    [Fact]
    public void CollectLights_RoomsOutOfView_AddNothing()
    {
        (Houses houses, float tile) = NewVillage();
        List<PointLight> lights = new();

        houses.Lights.Collect(lights, new ViewBounds(200f * tile, 200f * tile, 240f * tile, 230f * tile), 0f, night: 0f, steady: true);

        lights.Should().BeEmpty("rooms far outside the view light nothing on screen");
    }

    [Fact]
    public void CollectLights_SmithyWithStove_BurnsAForgeFire()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid(smithy: true);
        Step(houses, grid, Centre(23, 12, tile), 0f, reduceMotion: true);
        List<PointLight> lights = new();

        houses.Lights.Collect(lights, new ViewBounds(0f, 0f, 40f * tile, 30f * tile), 0f, night: 0f, steady: true);

        Vector2 stove = Centre(24, 11, tile);
        lights.Should().Contain(
            l => Vector2.Distance(l.Position, stove) < 1f && l.Radius > 100f && l.Color.R > l.Color.B * 2,
            "a smithy's stove is a wide, orange forge fire");
    }

    [Fact]
    public void TryGetRoomAt_SteppingIntoDoorwayOrOpenThreshold_TriggersImmediately_WhileClosedDoorwayOutsideDoesNot()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid();

        // Standing directly on the doorway tile (12, 14) triggers the interior immediately.
        houses.Place.TryGetBuildingBounds(grid, Centre(12, 14, tile), out _).Should().BeTrue();
        AlphaAt(houses, 12, 12, Centre(12, 14, tile)).Should().Be(0f);

        // 4 px outside a closed door stays outside; once opened, stepping up to the threshold triggers immediately.
        Vector2 nearThreshold = new(12.5f * tile, (15f * tile) + 4f);
        houses.Place.TryGetBuildingBounds(grid, nearThreshold, out _).Should().BeFalse();

        grid.SetDoorState(12, 14, DoorState.Open, out _).Should().BeTrue();
        houses.Place.TryGetBuildingBounds(grid, nearThreshold, out _).Should().BeTrue();

        // Further out on the porch stays outside.
        Vector2 porch = new(12.5f * tile, (15f * tile) + 16f);
        houses.Place.TryGetBuildingBounds(grid, porch, out _).Should().BeFalse();
    }

    [Fact]
    public void IsTileInBuilding_IncludesWallsDoorsAndAllRooms_ExcludesExteriorTiles()
    {
        (Houses houses, BuildingGrid grid, float tile) = NewVillageWithGrid();
        houses.Place.Follow(grid, Centre(12, 12, tile), 1f);
        int building = houses.Place.ActiveOrFading;
        building.Should().BeGreaterThanOrEqualTo(0);

        houses.InView.IsTileInBuilding(grid, 10, 10, building).Should().BeTrue("corner wall belongs to building");
        houses.InView.IsTileInBuilding(grid, 12, 14, building).Should().BeTrue("front door belongs to building");
        houses.InView.IsTileInBuilding(grid, 14, 12, building).Should().BeTrue("interior door belongs to building");
        houses.InView.IsTileInBuilding(grid, 12, 12, building).Should().BeTrue("west room belongs to building");
        houses.InView.IsTileInBuilding(grid, 16, 12, building).Should().BeTrue("east room belongs to building");

        houses.InView.IsTileInBuilding(grid, 12, 15, building).Should().BeFalse("porch outside front door is exterior");
        houses.InView.IsTileInBuilding(grid, 9, 12, building).Should().BeFalse("yard outside west wall is exterior");
    }

    [Fact]
    public void ActiveOrFadingBuilding_ANewScanFindsAnotherHouseFirst_KeepsTheHouseThatWasLeft()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 14, 14);
        Box(grid, 40, 10, 44, 14);
        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);

        // Only the east house is in view while the hero stands in it.
        houses.Survey.Refresh(grid, new ViewBounds(39f * tile, 9f * tile, 45f * tile, 15f * tile));
        houses.Place.Follow(grid, Centre(42, 12, tile), 1f);
        houses.Place.ActiveOrFading.Should().BeGreaterThanOrEqualTo(0);

        // Both come into view as the hero steps out and the darkness around the house fades.
        houses.Survey.Refresh(grid, new ViewBounds(9f * tile, 9f * tile, 45f * tile, 15f * tile));
        houses.Place.Follow(grid, Centre(42, 17, tile), 0.9f);
        int fading = houses.Place.ActiveOrFading;

        houses.InView.IsTileInBuilding(grid, 42, 12, fading).Should().BeTrue("the house the hero left is the one that fades");
        houses.InView.IsTileInBuilding(grid, 12, 12, fading).Should().BeFalse();
    }

    // A room is what the engine calls a room: dry, indoors for rain, crops and fishing, and so roofed in the picture.
    [Theory]
    [InlineData(12, 12)]
    [InlineData(17, 17)]
    [InlineData(20, 15)]
    [InlineData(43, 7)]
    public void Refresh_AnyRoomTheEngineKnows_HasARoof(int wide, int high)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 11 + wide, 11 + high);
        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);

        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 60f * tile, 40f * tile));

        houses.InView.IsRoofedTile(11, 11).Should().Be(RoomDetector.IsTileEnclosed(11, 11, grid.IsRoomBoundaryAt));
    }

    // A wide house front costs many quads of its own; the roof above it still has its rows from the eave to the top.
    [Theory]
    [InlineData(17, 17, 0)]
    [InlineData(30, 9, 0)]
    [InlineData(17, 17, 3)]
    [InlineData(17, 17, 6)]
    public void Draw_LargeHall_HasShingleRowsOverItsWholeRoof(int wide, int high, int sideRooms)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 11 + wide, 11 + high);

        // Small rooms along the east wall make one house of it, and share its quads.
        for (int i = 0; i < sideRooms; i++)
        {
            Box(grid, 11 + wide, 10 + (i * 3), 14 + wide, 13 + (i * 3));
        }

        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 60f * tile, 40f * tile));
        uint rowLine = new ColorRgba(86, 28, 40).PackedValue;
        using GeometryCapture capture = new();

        IReadOnlyList<VertexColor> vertices = capture.Draw(batch =>
            RoofDrawing.DrawAll(houses, batch, grid, 60f * tile, 40f * tile, 1f, 0f, SunShadow.At(10f, 0f)));

        float top = 10f * tile;
        float span = high * tile;
        for (int quarter = 0; quarter < 4; quarter++)
        {
            float from = top + (span * quarter * 0.25f);
            vertices.Should().Contain(
                v => v.Color == rowLine && v.Position.Y >= from && v.Position.Y < from + (span * 0.25f) &&
                    v.Position.X < (11 + wide) * tile,
                $"quarter {quarter} of the roof has a row line");
        }

        vertices.Count.Should().BeLessThanOrEqualTo(QuadBudget.PerHouse * 4);
    }

    // A hall with a corner taken is drawn row by row: its whole roof still has rows and joints, down to the eave.
    [Fact]
    public void Draw_LargeIrregularHall_IsShingledDownToTheEave()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 28, 28);
        Box(grid, 10, 10, 14, 14);
        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 60f * tile, 40f * tile));
        uint rowLine = new ColorRgba(86, 28, 40).PackedValue;
        using GeometryCapture capture = new();

        IReadOnlyList<VertexColor> vertices = capture.Draw(batch =>
            RoofDrawing.DrawAll(houses, batch, grid, 60f * tile, 40f * tile, 1f, 0f, SunShadow.At(10f, 0f)));

        for (int row = 16; row < 27; row += 2)
        {
            vertices.Should().Contain(
                v => v.Color == rowLine && v.Position.Y >= row * tile && v.Position.Y < (row + 2) * tile && v.Position.X > 16f * tile,
                $"the roof has rows at tile row {row}");
        }

        vertices.Count.Should().BeLessThanOrEqualTo(QuadBudget.PerHouse * 4);
    }

    [Fact]
    public void Roofs_and_lamps_allocate_nothing_in_a_frame()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 18, 14);
        Place(grid, StructureKind.WoodDoor, 14, 14);
        Place(grid, StructureKind.Stove, 11, 11);
        Place(grid, StructureKind.ForgeAnvil, 12, 11);
        grid.ForcePlaceStructure(9, 16, StructureKind.RoofPillar);
        grid.ForcePlaceStructure(13, 16, StructureKind.RoofPillar);
        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * tile, 30f * tile));
        PillarLampRenderer lamps = new();
        List<HouseLayer> layers = new(64);
        List<PointLight> lights = new(64);
        RectangleF view = new(0f, 0f, 30f * tile, 20f * tile);
        using GeometryCapture capture = new();
        GeometryBatch batch = capture.Batch;
        SunShadow.State sun = SunShadow.At(10f, 0f);

        void Frame(int i)
        {
            // The hero walks in and out of the house, so roofs fade both ways while the frames are counted.
            Vector2 player = Centre(14, i % 120 < 60 ? 12 : 18, tile);
            Step(houses, grid, player, 1f / 60f, reduceMotion: false);
            lights.Clear();
            layers.Clear();
            batch.Begin();
            houses.Renderer.DrawShadows(batch, ViewBounds.Of(in view), in sun);
            houses.Lights.Collect(lights, ViewBounds.Of(in view), i / 60f, 1f, steady: false);
            houses.Renderer.CollectLayers(layers, ViewBounds.Of(in view));
            foreach (HouseLayer layer in CollectionsMarshal.AsSpan(layers))
            {
                houses.Renderer.DrawLayer(batch, grid, in layer, i / 60f, 1f, in sun, wind: default);
            }

            FireScene scene = new(i / 60f, 1.5f, 0f, true, false, false, true, Wind: default);
            lamps.Draw(batch, world, WorldKind.TownHub, lights, in view, in scene, 1f, rich: true);
            lamps.Glass.Draw(batch, Matrix4x4.Identity, 1280, 720, new RectangleF(player.X - 11f, player.Y - 38f, 22f, 45f), []);
            houses.Mask.Draw(batch, grid, 1f, in view, stepped: true);
            batch.End();
        }

        AllocationResult result = AllocationProbe.Measure(600, warmupIterations: 600, Frame);

        result.Bytes.Should().Be(0, result.ToString());
    }

    private static (Houses Houses, float TileSize) NewVillage(bool smithy = false)
    {
        (Houses houses, _, float tile) = NewVillageWithGrid(smithy);
        return (houses, tile);
    }

    private static (Houses Houses, BuildingGrid Grid, float TileSize) NewVillageWithGrid(bool smithy = false)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        BuildingGrid grid = world.Buildings;
        Box(grid, 10, 10, 18, 14);
        for (int y = 11; y <= 13; y++)
        {
            Place(grid, y == 12 ? StructureKind.WoodDoor : StructureKind.WoodWall, 14, y);
        }

        Place(grid, StructureKind.WoodDoor, 12, 14);
        Box(grid, 21, 10, 25, 14);
        Place(grid, StructureKind.WoodDoor, 23, 14);
        if (smithy)
        {
            Place(grid, StructureKind.Stove, 24, 11);
            Place(grid, StructureKind.ForgeAnvil, 22, 11);
        }

        float tile = world.TileSize;
        Houses houses = new(tile, world.Generator);
        houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, 40f * tile, 30f * tile));
        return (houses, grid, tile);
    }

    // The roof over a tile for a hero standing at a position, as the next frame would draw it.
    private static float AlphaAt(Houses houses, int tileX, int tileY, Vector2 player)
    {
        Step(houses, new BuildingGrid(s_structures, PieceListeners.None), player, 0f, reduceMotion: true);
        return houses.Opacity.OfTile(tileX, tileY);
    }

    // One frame of a hero standing at a position.
    private static void Step(Houses houses, BuildingGrid grid, Vector2 player, float dt, bool reduceMotion)
    {
        houses.Place.Follow(grid, player, 0f);
        houses.Opacity.Follow(new RectangleF(player.X - 11f, player.Y - 29f, 22f, 36f), dt, reduceMotion);
    }

    private static void Box(BuildingGrid grid, int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x <= x1; x++)
        {
            Place(grid, StructureKind.WoodWall, x, y0);
            Place(grid, StructureKind.WoodWall, x, y1);
        }

        for (int y = y0 + 1; y < y1; y++)
        {
            Place(grid, StructureKind.WoodWall, x0, y);
            Place(grid, StructureKind.WoodWall, x1, y);
        }
    }

    private static void Place(BuildingGrid grid, StructureKind type, int x, int y)
    {
        s_structures.TryGet(type, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();
        grid.PlaceStructure(x, y, in tile);
    }

    private static Vector2 Centre(int x, int y, float tile) => new((x + 0.5f) * tile, (y + 0.5f) * tile);
}
