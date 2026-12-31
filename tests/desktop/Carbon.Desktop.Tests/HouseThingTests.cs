// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt.Compilation.World;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a household keeps against its front, and where.</summary>
public sealed class HouseThingTests
{
    private const float Tile = 32f;

    [Fact]
    public void An_empty_house_shows_nobodys_things()
    {
        Houses houses = Survey(Room(9, StructureKind.WoodWall));

        houses.InView.Room(0).Use.Should().Be(HouseUses.None);
        houses.Fronts.ThingsOf(0).Length.Should().Be(0);
    }

    [Theory]
    [InlineData(StructureKind.WoodBed, HouseUses.Home)]
    [InlineData(StructureKind.Stove, HouseUses.Home)]
    [InlineData(StructureKind.ForgeAnvil, HouseUses.Smithy)]
    public void Who_lives_there_decides_what_hangs_outside(StructureKind furniture, HouseUses use)
    {
        ChunkWorld2D world = Room(9, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(11, 11, furniture);

        Houses houses = Survey(world);

        houses.InView.Room(0).Use.Should().Be(use);
        ReadOnlySpan<WallThing> things = houses.Fronts.ThingsOf(0);
        things.Length.Should().BeGreaterThan(0);
        foreach (WallThing thing in things)
        {
            (thing.Art.Homes & use).Should().Be(use, thing.Art.Id);
        }
    }

    [Theory]
    [InlineData(StructureKind.StoneWall)]
    [InlineData(StructureKind.SandstoneWall)]
    public void An_inn_hangs_each_of_its_own_things_once(StructureKind wall)
    {
        ChunkWorld2D world = Room(13, wall);
        world.Buildings.ForcePlaceStructure(11, 11, StructureKind.WoodBed);
        world.Buildings.ForcePlaceStructure(12, 16, StructureKind.InnSign);

        Houses houses = Survey(world);

        houses.InView.Room(0).Use.Should().Be(HouseUses.Inn);
        List<CompiledHouseArt> arts = [];
        foreach (WallThing thing in houses.Fronts.ThingsOf(0))
        {
            arts.Add(thing.Art);
        }

        arts.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        arts.Should().OnlyContain(art => (art.Homes & HouseUses.Inn) != 0);
    }

    [Fact]
    public void No_house_hangs_the_same_thing_twice()
    {
        // Two homes under one roof, each with its own run of south wall.
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        for (int y = 10; y <= 16; y++)
        {
            for (int x = 4; x <= 30; x++)
            {
                bool rim = x is 4 or 17 or 30 || y is 10 or 16;
                StructureKind kind = x is 10 or 23 && y == 16 ? StructureKind.WoodDoor : rim ? StructureKind.WoodWall : StructureKind.StoneFloor;
                world.Buildings.ForcePlaceStructure(x, y, kind);
            }
        }

        world.Buildings.ForcePlaceStructure(5, 11, StructureKind.WoodBed);
        world.Buildings.ForcePlaceStructure(18, 11, StructureKind.WoodBed);
        Houses houses = new(Tile, world.Generator);
        houses.Shelf.Use(ShippedHouseThings.All);

        houses.Survey.Refresh(world.Buildings, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile));

        List<string> hung = [];
        for (int room = 0; room < houses.InView.RoomCount; room++)
        {
            foreach (WallThing thing in houses.Fronts.ThingsOf(room))
            {
                hung.Add(thing.Art.Id);
            }
        }

        houses.InView.BuildingCount.Should().Be(1);
        hung.Should().HaveCountGreaterThan(2).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void No_thing_of_a_house_covers_a_door_window_or_sign()
    {
        int seen = 0;
        foreach (int wide in Enumerable.Range(4, 14))
        {
            foreach (StructureKind wall in new[] { StructureKind.WoodWall, StructureKind.StoneWall, StructureKind.SandstoneWall })
            {
                foreach (StructureKind furniture in new[] { StructureKind.WoodBed, StructureKind.ForgeAnvil, StructureKind.MarketStall })
                {
                    ChunkWorld2D world = Room(wide, wall);
                    bool stall = furniture == StructureKind.MarketStall;
                    world.Buildings.ForcePlaceStructure(11, stall ? 16 : 11, furniture);
                    Houses houses = Survey(world);
                    seen += houses.Fronts.ThingsOf(0).Length;

                    Check(houses, world, wide);
                }
            }
        }

        seen.Should().BeGreaterThan(150, "most houses have room for something");
    }

    [Fact]
    public void The_things_of_a_large_clay_house_stay_within_its_quads_walls_and_roof_together()
    {
        // Two rooms of 60 floor tiles side by side, each with a bed and a door in its south wall.
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        for (int y = 10; y <= 16; y++)
        {
            for (int x = 4; x <= 30; x++)
            {
                bool rim = x is 4 or 17 or 30 || y is 10 or 16;
                StructureKind kind = x is 10 or 23 && y == 16 ? StructureKind.WoodDoor : rim ? StructureKind.SandstoneWall : StructureKind.StoneFloor;
                world.Buildings.ForcePlaceStructure(x, y, kind);
            }
        }

        world.Buildings.ForcePlaceStructure(5, 11, StructureKind.WoodBed);
        world.Buildings.ForcePlaceStructure(18, 11, StructureKind.WoodBed);
        Houses houses = new(Tile, world.Generator);
        houses.Shelf.Use(ShippedHouseThings.All);

        houses.Survey.Refresh(world.Buildings, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile));

        houses.InView.RoomCount.Should().Be(2);
        houses.InView.BuildingCount.Should().Be(1);
        int walls = 0;
        int roofs = 0;
        for (int room = 0; room < 2; room++)
        {
            foreach (WallThing thing in houses.Fronts.ThingsOf(room))
            {
                walls += thing.Art.Shapes.Length;
            }

            foreach (DeckThing thing in houses.Decks.ThingsOf(room))
            {
                roofs += thing.Art.Shapes.Length;
            }
        }

        walls.Should().BeGreaterThan(0);
        (walls + roofs).Should().BeLessThanOrEqualTo(60);
    }

    [Theory]
    [InlineData("\"kind\": \"ellipse\", \"x\": 1, \"y\": 1, \"rx\": 2, \"ry\": 2", 0)]
    [InlineData("\"kind\": \"rect\", \"x\": 1, \"y\": 1, \"w\": 2, \"h\": 2", 1)]
    [InlineData("\"kind\": \"rect\", \"x\": 40, \"y\": 1, \"w\": 20, \"h\": 2", 0)]
    public void A_thing_that_is_not_flat_rectangles_in_its_box_is_refused_by_name(string shape, int shade)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(path, $$"""
            { "id": "crooked", "on": "wall", "homes": ["home"], "walls": ["clay"],
              "shapes": [ { {{shape}}, "color": "#FFFFFF", "shade": {{shade}} } ] }
            """);
        try
        {
            Action compile = () => HouseArtCompiler.Compile(path);

            compile.Should().Throw<InvalidDataException>().WithMessage("*crooked*");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void Check(Houses houses, ChunkWorld2D world, int wide)
    {
        List<(float From, float To)> taken = [];
        foreach (HouseFrontLayout.Window window in houses.Fronts.WindowsOf(0))
        {
            taken.Add((window.X - 8f, window.X + 8f));
        }

        for (int column = 10; column < 10 + wide; column++)
        {
            if (HouseFrontLayout.TryGetDoor(world.Buildings, column, 14, out _))
            {
                taken.Add(((column * Tile) + 5f, (column * Tile) + 27f));
            }
        }

        int sign = houses.Fronts.SignColumnOf(0);
        if (sign != int.MinValue)
        {
            taken.Add(((sign * Tile) + 4f, (sign * Tile) + 28f));
        }

        foreach (WallThing thing in houses.Fronts.ThingsOf(0))
        {
            float right = thing.X + thing.Art.Width;
            thing.X.Should().BeGreaterThanOrEqualTo(10 * Tile);
            right.Should().BeLessThanOrEqualTo((10 + wide) * Tile);
            taken.Should().NotContain(t => thing.X < t.To && t.From < right, $"{thing.Art.Id} on a front {wide} wide");
            taken.Add((thing.X, right));
        }
    }

    // A room of rows 10..14 from column 10, its door in the middle of the south wall.
    private static ChunkWorld2D Room(int wide, StructureKind wall)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        int right = 10 + wide - 1;
        for (int y = 10; y <= 14; y++)
        {
            for (int x = 10; x <= right; x++)
            {
                bool rim = x == 10 || x == right || y is 10 or 14;
                StructureKind kind = x == 10 + (wide / 2) && y == 14 ? StructureKind.WoodDoor : rim ? wall : StructureKind.StoneFloor;
                world.Buildings.ForcePlaceStructure(x, y, kind);
            }
        }

        return world;
    }

    private static Houses Survey(ChunkWorld2D world)
    {
        Houses houses = new(Tile, world.Generator);
        houses.Shelf.Use(ShippedHouseThings.All);
        houses.Survey.Refresh(world.Buildings, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile));
        houses.InView.RoomCount.Should().Be(1);
        return houses;
    }
}
