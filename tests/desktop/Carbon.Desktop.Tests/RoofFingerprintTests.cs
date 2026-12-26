// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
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

/// <summary>
/// The picture of a fixed set of houses, quad by quad: every position, size, colour and their order, and every light a
/// house sheds at noon, dusk and night. A change of these numbers is a change of what the player sees.
/// </summary>
public sealed class RoofFingerprintTests
{
    private const float Tile = 32f;

    private static readonly StructureCatalog s_structures = StructureCatalog.LoadEmbedded();

    public enum Door
    {
        South,
        West,
        East,
        North,
    }

    public sealed record House(
        string Name,
        StructureKind Wall,
        bool Irregular,
        bool Snow = false,
        Door Door = Door.South,
        bool Open = false,
        bool Stove = true,
        bool Forge = false,
        bool Shelves = false,
        bool Neighbour = false,
        bool PlankFloor = false,
        int Wide = 9,
        int High = 7)
    {
        public override string ToString() => this.Name;
    }

    private static readonly House[] s_houses =
    [
        new("shingle", StructureKind.WoodWall, false),
        new("shingle_snow", StructureKind.WoodWall, false, Snow: true),
        new("shingle_irregular", StructureKind.WoodWall, true, Door: Door.North),
        new("shingle_irregular_snow", StructureKind.WoodWall, true, Snow: true, Door: Door.West),
        new("thatch", StructureKind.WoodWall, false, Door: Door.West, PlankFloor: true),
        new("thatch_snow", StructureKind.WoodWall, false, Snow: true, Door: Door.East, PlankFloor: true),
        new("thatch_irregular", StructureKind.WoodWall, true, PlankFloor: true),
        new("thatch_irregular_snow", StructureKind.WoodWall, true, Snow: true, PlankFloor: true),
        new("slate", StructureKind.StoneWall, false, Door: Door.North),
        new("slate_snow", StructureKind.StoneWall, false, Snow: true, Stove: false),
        new("slate_irregular", StructureKind.StoneWall, true, Door: Door.East),
        new("slate_irregular_snow", StructureKind.StoneWall, true, Snow: true, Stove: false),
        new("clay", StructureKind.SandstoneWall, false),
        new("clay_snow", StructureKind.SandstoneWall, false, Snow: true, Door: Door.North),
        new("clay_irregular", StructureKind.SandstoneWall, true, Door: Door.North),
        new("clay_irregular_snow", StructureKind.SandstoneWall, true, Snow: true),
        new("metal", StructureKind.MetalWall, false, Door: Door.East),
        new("metal_snow", StructureKind.MetalWall, false, Snow: true),
        new("metal_irregular", StructureKind.MetalWall, true),
        new("metal_irregular_snow", StructureKind.MetalWall, true, Snow: true, Door: Door.North),
        new("smithy", StructureKind.WoodWall, false, Forge: true),
        new("store_open_door", StructureKind.StoneWall, false, Open: true, Stove: false, Shelves: true),
        new("tall", StructureKind.WoodWall, false, Wide: 6, High: 11),
        new("neighbours", StructureKind.WoodWall, false, Neighbour: true, Forge: true),
        new("hall", StructureKind.WoodWall, false, Wide: 19, High: 19, Neighbour: true),
        new("hall_slate_irregular_snow", StructureKind.StoneWall, true, Snow: true, Wide: 19, High: 19),
    ];

    private static readonly Dictionary<string, (int Vertices, ulong Picture, int Lights, ulong Glow)> s_expected = new()
    {
        ["shingle"] = (29528, 0xEC613B4FEA94C1F5UL, 90, 0xFED7E8F717BD3EFDUL),
        ["shingle_snow"] = (31496, 0xA14A3FE34C1E2AD5UL, 90, 0xFED7E8F717BD3EFDUL),
        ["shingle_irregular"] = (35640, 0x33CCA767D2ABC3D9UL, 98, 0x62BB4CAD50B61265UL),
        ["shingle_irregular_snow"] = (37380, 0xFB20975CA92913A5UL, 98, 0x11A464D4B5F03A95UL),
        ["thatch"] = (30552, 0x9AD8F44E08BFD3B5UL, 90, 0x4F84B0EAAC2AD031UL),
        ["thatch_snow"] = (32520, 0xF4F8A0996FEE3AF5UL, 90, 0x1F3D0CC441254809UL),
        ["thatch_irregular"] = (34960, 0xEA4993DB5A3B93E5UL, 98, 0x69CC570D49BB1FD5UL),
        ["thatch_irregular_snow"] = (36700, 0x82D569F01CD743CDUL, 98, 0x69CC570D49BB1FD5UL),
        ["slate"] = (30048, 0xE42D9FCB696B3D85UL, 90, 0xF8A0694626BA6FF1UL),
        ["slate_snow"] = (33896, 0x6CAF9BA41A3F4475UL, 84, 0x99D6726C2DF51365UL),
        ["slate_irregular"] = (37380, 0x27F6854DD4719D21UL, 98, 0x9011452F4327D2A5UL),
        ["slate_irregular_snow"] = (39940, 0x1E53BA566E5DB871UL, 92, 0x80FF4C39D95A83E5UL),
        ["clay"] = (15368, 0xBE46EFD7DDF43065UL, 90, 0xFED7E8F717BD3EFDUL),
        ["clay_snow"] = (22608, 0xE9D70AB3626F7105UL, 90, 0xF8A0694626BA6FF1UL),
        ["clay_irregular"] = (35040, 0x9F0733CC8CBA34B1UL, 98, 0x62BB4CAD50B61265UL),
        ["clay_irregular_snow"] = (35080, 0x4D72C44985BEF871UL, 98, 0x69CC570D49BB1FD5UL),
        ["metal"] = (30840, 0x1A080959CE900195UL, 90, 0x1F3D0CC441254809UL),
        ["metal_snow"] = (32168, 0xAECB46118A5F9E35UL, 90, 0xFED7E8F717BD3EFDUL),
        ["metal_irregular"] = (35800, 0x3D4899D60BA6F219UL, 98, 0x69CC570D49BB1FD5UL),
        ["metal_irregular_snow"] = (37740, 0xF23F960F7361FD45UL, 98, 0x62BB4CAD50B61265UL),
        ["smithy"] = (30296, 0x6DAF9D2B04A226F5UL, 90, 0x2240EFF7053C2465UL),
        ["store_open_door"] = (24300, 0x38D99E52047314E9UL, 78, 0x89FE13FBAA3FCEA5UL),
        ["tall"] = (30760, 0xDDD5FEF51BCF0185UL, 74, 0x26058DAF2C3084F5UL),
        ["neighbours"] = (32664, 0xC662AFEBCEECD2A1UL, 126, 0xD52BAD1343E55205UL),
        ["hall"] = (41544, 0x586580615ACD403DUL, 126, 0x48D0B26C49364375UL),
        ["hall_slate_irregular_snow"] = (37976, 0xD45916F9ACD8F205UL, 90, 0x1C95D45A4D7672EDUL),
    };

    public static TheoryData<int> Houses()
    {
        TheoryData<int> data = [];
        for (int i = 0; i < s_houses.Length; i++)
        {
            data.Add(i);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Houses))]
    public void Draw_FixedHouse_PutsTheSameQuadsAndLights(int index)
    {
        House house = s_houses[index];
        BuildingGrid grid = Build(house);
        using GeometryCapture capture = new();
        Painter painter = new(new Ground(house.Snow ? BiomeKind.FrozenTundra : BiomeKind.LushPlains));
        Fingerprint picture = new();
        Fingerprint glow = new();
        int vertices = 0;
        int lights = 0;

        // Inside the house, then at its south wall and ever further: five opacities of its roof.
        float centre = (10 + (house.Wide * 0.5f)) * Tile;
        float south = (10 + house.High) * Tile;
        Vector2[] players =
        [
            new(centre, (10 + 2.5f) * Tile),
            new(centre, south + 8f),
            new(centre, south + (1f * Tile)),
            new(centre, south + (2f * Tile)),
            new(centre, south + (12f * Tile)),
        ];
        if (house.Open)
        {
            players[1] = new Vector2((10 + (house.Wide / 2) + 0.5f) * Tile, south + 4f);
        }

        foreach (Vector2 player in players)
        {
            foreach (SunShadow.State sun in new[] { default, SunShadow.At(10f, 0f) })
            {
                foreach (float night in new[] { 0f, 0.4f, 1f })
                {
                    IReadOnlyList<VertexColor> drawn = capture.Draw(batch => painter.Draw(batch, grid, player, night, in sun));
                    vertices += drawn.Count;
                    foreach (VertexColor vertex in drawn)
                    {
                        picture.Add(vertex.Position.X);
                        picture.Add(vertex.Position.Y);
                        picture.Add(vertex.Color);
                    }

                    List<PointLight> shed = painter.Lights(night);
                    lights += shed.Count;
                    foreach (PointLight light in shed)
                    {
                        glow.Add(light.Position.X);
                        glow.Add(light.Position.Y);
                        glow.Add(light.Radius);
                        glow.Add(light.Color.PackedValue);
                        glow.Add(light.Intensity);
                    }
                }
            }
        }

        (vertices, picture.Value, lights, glow.Value).Should().Be(s_expected.GetValueOrDefault(house.Name), house.Name);
    }

    private static BuildingGrid Build(House house)
    {
        BuildingGrid grid = new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)).Buildings;
        int right = 10 + house.Wide - 1;
        int bottom = 10 + house.High - 1;

        // An irregular house is missing its north-west corner.
        (int X, int Y)[] corners = house.Irregular
            ? [(14, 10), (right, 10), (right, bottom), (10, bottom), (10, 13), (14, 13), (14, 10)]
            : [(10, 10), (right, 10), (right, bottom), (10, bottom), (10, 10)];
        for (int i = 0; i + 1 < corners.Length; i++)
        {
            (int x, int y) = corners[i];
            while ((x, y) != corners[i + 1])
            {
                Place(grid, house.Wall, x, y);
                x += Math.Sign(corners[i + 1].X - x);
                y += Math.Sign(corners[i + 1].Y - y);
            }
        }

        (int doorX, int doorY) = house.Door switch
        {
            Door.West => (10, bottom - 2),
            Door.East => (right, bottom - 2),
            Door.North => (right - 3, 10),
            Door.South or _ => (10 + (house.Wide / 2), bottom),
        };
        Place(grid, StructureKind.WoodDoor, doorX, doorY);
        if (house.Open)
        {
            grid.SetDoorState(doorX, doorY, DoorState.Open, out _).Should().BeTrue();
        }

        if (house.PlankFloor)
        {
            Place(grid, StructureKind.PlankDeck, right - 1, bottom - 1);
        }

        if (house.Stove)
        {
            Place(grid, StructureKind.Stove, right - 2, 11);
        }

        if (house.Forge)
        {
            Place(grid, StructureKind.ForgeAnvil, right - 3, 11);
        }

        if (house.Shelves)
        {
            for (int i = 1; i <= 3; i++)
            {
                Place(grid, StructureKind.WoodShelf, 10 + i, 11);
            }
        }

        // A smaller house on the other side of the east wall.
        if (house.Neighbour)
        {
            for (int x = right; x <= right + 5; x++)
            {
                Place(grid, house.Wall, x, bottom - 4);
                Place(grid, house.Wall, x, bottom);
            }

            for (int y = bottom - 3; y < bottom; y++)
            {
                Place(grid, house.Wall, right + 5, y);
            }

            Place(grid, StructureKind.WoodDoor, right + 3, bottom);
        }

        return grid;
    }

    private static void Place(BuildingGrid grid, StructureKind type, int x, int y)
    {
        s_structures.TryGet(type, out StructureDefinition definition).Should().BeTrue();
        StructureTile tile = definition.CreateTile();
        grid.PlaceStructure(x, y, in tile);
    }

    // What the world scene asks of the houses in one frame.
    private sealed class Painter(ITileSource ground)
    {
        private const float View = 48f * Tile;

        private readonly Houses _houses = new(Tile, ground);

        public void Draw(GeometryBatch batch, BuildingGrid grid, Vector2 player, float night, in SunShadow.State sun)
        {
            float blend = sun.Length > 0f ? 1f : 0.5f;
            _houses.Survey.Refresh(grid, new ViewBounds(0f, 0f, View, View));
            _houses.Place.Follow(grid, player, blend);
            _houses.Opacity.Follow(new RectangleF(player.X - 11f, player.Y - 29f, 22f, 36f), 0f, reduceMotion: true);
            _houses.Renderer.DrawShadows(batch, new ViewBounds(0f, 0f, View, View), in sun);
            RoofDrawing.DrawAll(_houses, batch, grid, View, View, 1.3f, night, in sun);
            _houses.Mask.Draw(batch, grid, blend, new RectangleF(0f, 0f, View, View), stepped: sun.Length > 0f);
        }

        public List<PointLight> Lights(float night)
        {
            List<PointLight> lights = [];
            _houses.Lights.Collect(lights, new ViewBounds(0f, 0f, View, View), 1.3f, night, steady: false);
            return lights;
        }
    }

    // FNV-1a over values rounded to a 256th, so that the last bit of a sine on another machine is not a change.
    private struct Fingerprint
    {
        private ulong _hash;

        public readonly ulong Value => _hash;

        public void Add(float value) => this.Add((uint)(int)MathF.Round(value * 256f));

        public void Add(uint value)
        {
            _hash = _hash == 0UL ? 14695981039346656037UL : _hash;
            for (int i = 0; i < 4; i++)
            {
                _hash = unchecked((_hash ^ (byte)(value >> (i * 8))) * 1099511628211UL);
            }
        }
    }

    private sealed class Ground(BiomeKind biome) : ITileSource
    {
        public MapTile SampleTile(int worldX, int worldY) => new(biome, 0f, 0f, 0f, IsSolid: false, Variant: 0);
    }
}
