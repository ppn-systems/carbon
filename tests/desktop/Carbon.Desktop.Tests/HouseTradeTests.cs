// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a house is by: the anvil or the stall in its rooms, else the one on the open floor before its door.</summary>
public sealed class HouseTradeTests
{
    private const float Tile = 32f;

    // A stone room over columns and rows 10..14 with its door in the middle of one side.
    [Theory]
    [InlineData(12, 10, 13, 8)] // door north
    [InlineData(14, 12, 16, 13)] // east
    [InlineData(12, 14, 13, 16)] // south
    [InlineData(10, 12, 8, 13)] // west
    public void A_smithy_with_its_anvil_in_the_yard_hangs_out_the_anvil(int doorX, int doorY, int anvilX, int anvilY)
    {
        ChunkWorld2D world = Room(doorX, doorY);
        world.Buildings.ForcePlaceStructure(11, 11, StructureKind.Stove);
        world.Buildings.ForcePlaceStructure(anvilX, anvilY, StructureKind.ForgeAnvil);

        Houses houses = Survey(world);

        houses.InView.TradeOf(0).Should().Be(RoofEmblem.Anvil);
        houses.Fronts.SignColumnOf(0).Should().NotBe(int.MinValue, "the sign hangs on the south wall");
        Vector2 inside = new(12.5f * Tile, 12.5f * Tile);
        houses.Place.Follow(world.Buildings, inside, 0f);
        houses.Opacity.Follow(new RectangleF(inside.X - 11f, inside.Y - 29f, 22f, 36f), 0f, reduceMotion: true);
        List<PointLight> lights = [];
        houses.Lights.Collect(lights, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile), 0f, night: 0f, steady: true);
        lights.Should().Contain(light => light.Radius == 130f, "a smithy's stove burns as a forge");
    }

    [Fact]
    public void A_stall_before_the_door_says_goods()
    {
        ChunkWorld2D world = Room(12, 14);
        world.Buildings.ForcePlaceStructure(11, 17, StructureKind.MarketStall);

        Survey(world).InView.TradeOf(0).Should().Be(RoofEmblem.Goods);
    }

    [Fact]
    public void Goods_in_the_rooms_beat_an_anvil_in_the_yard_for_sign_light_and_walls()
    {
        ChunkWorld2D world = Room(12, 14);
        world.Buildings.ForcePlaceStructure(11, 11, StructureKind.Stove);
        world.Buildings.ForcePlaceStructure(12, 11, StructureKind.WoodShelf);
        world.Buildings.ForcePlaceStructure(13, 11, StructureKind.WoodShelf);
        world.Buildings.ForcePlaceStructure(13, 12, StructureKind.WoodShelf);
        world.Buildings.ForcePlaceStructure(12, 16, StructureKind.ForgeAnvil);

        Houses houses = Survey(world);

        houses.InView.TradeOf(0).Should().Be(RoofEmblem.Goods);
        houses.InView.Room(0).Emblem.Should().Be(RoofEmblem.Goods);
        houses.InView.Room(0).Use.Should().Be(HouseUses.Shop);
    }

    [Theory]
    [InlineData(12, 18)] // four rows out
    [InlineData(12, 8)] // before a wall that has no door
    [InlineData(20, 15)] // past the side of the house
    public void An_anvil_that_is_not_before_the_door_says_nothing(int x, int y)
    {
        ChunkWorld2D world = Room(12, 14);
        world.Buildings.ForcePlaceStructure(x, y, StructureKind.ForgeAnvil);

        Survey(world).InView.TradeOf(0).Should().Be(RoofEmblem.None);
    }

    [Fact]
    public void A_wall_before_the_door_hides_what_stands_behind_it()
    {
        ChunkWorld2D world = Room(12, 14);
        for (int x = 9; x <= 15; x++)
        {
            world.Buildings.ForcePlaceStructure(x, 16, StructureKind.StoneWall);
        }

        world.Buildings.ForcePlaceStructure(12, 17, StructureKind.ForgeAnvil);

        Survey(world).InView.TradeOf(0).Should().Be(RoofEmblem.None);
    }

    private static ChunkWorld2D Room(int doorX, int doorY)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.Chunks.GetOrCreate(0, 0);
        for (int y = 10; y <= 14; y++)
        {
            for (int x = 10; x <= 14; x++)
            {
                bool rim = x is 10 or 14 || y is 10 or 14;
                StructureKind kind = x == doorX && y == doorY ? StructureKind.WoodDoor : rim ? StructureKind.StoneWall : StructureKind.StoneFloor;
                world.Buildings.ForcePlaceStructure(x, y, kind);
            }
        }

        return world;
    }

    private static Houses Survey(ChunkWorld2D world)
    {
        Houses houses = new(Tile, world.Generator);
        houses.Survey.Refresh(world.Buildings, new ViewBounds(0f, 0f, 40f * Tile, 30f * Tile));
        houses.InView.RoomCount.Should().Be(1);
        return houses;
    }
}
