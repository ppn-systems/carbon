// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Tests.Fakes;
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
        ["shingle"] = (27728, 0x4CF092BF56E6E795UL, 122, 0x0FA5BA2D7E6C0D5DUL),
        ["shingle_snow"] = (28256, 0xAEE4802E02FC9A09UL, 122, 0x0FA5BA2D7E6C0D5DUL),
        ["shingle_irregular"] = (35640, 0xD3FB3586800975CDUL, 130, 0xDD597B6402030575UL),
        ["shingle_irregular_snow"] = (35820, 0xBDE23DB22E16EE71UL, 130, 0x66067DEB453676CDUL),
        ["thatch"] = (28752, 0x0CE32D704EB9069DUL, 122, 0xE11CFE576B3F54FDUL),
        ["thatch_snow"] = (25056, 0xD3221A304E8A03E9UL, 122, 0x6204D6231083DB85UL),
        ["thatch_irregular"] = (34960, 0x5F9DE74483769ADDUL, 130, 0xA441190F0744698DUL),
        ["thatch_irregular_snow"] = (35400, 0x28E2849C65213EA5UL, 130, 0xA441190F0744698DUL),
        ["slate"] = (28248, 0x4BBC25B8D00D890DUL, 122, 0xA16608E82FFD8F4DUL),
        ["slate_snow"] = (24464, 0x94D4731490DDE60DUL, 92, 0x8F54959D1A0E6A45UL),
        ["slate_irregular"] = (37380, 0x5BDF1DB1A69D2541UL, 130, 0x7D42075D25FF1E45UL),
        ["slate_irregular_snow"] = (37660, 0x6E750B14590148A1UL, 100, 0x187901F8244F431DUL),
        ["clay"] = (10304, 0x9DA659ABABAD02E9UL, 122, 0x0FA5BA2D7E6C0D5DUL),
        ["clay_snow"] = (11304, 0x4FB23019DF78B829UL, 122, 0xA16608E82FFD8F4DUL),
        ["clay_irregular"] = (35040, 0x785564141AE52095UL, 130, 0xDD597B6402030575UL),
        ["clay_irregular_snow"] = (35300, 0xD5B971112B203345UL, 130, 0xA441190F0744698DUL),
        ["metal"] = (29040, 0x7F1BCD9BC203A8BDUL, 122, 0x6204D6231083DB85UL),
        ["metal_snow"] = (23552, 0x6CC9C0B29AEF1B1DUL, 122, 0x0FA5BA2D7E6C0D5DUL),
        ["metal_irregular"] = (35800, 0x2F898F9E20C1F59DUL, 130, 0xA441190F0744698DUL),
        ["metal_irregular_snow"] = (36000, 0x5129AC4D5628B851UL, 130, 0xDD597B6402030575UL),
        ["smithy"] = (28496, 0xCDC9D5929433667DUL, 122, 0x3D280A73B9F15865UL),
        ["store_open_door"] = (22500, 0x880928B5BE321379UL, 84, 0x4A0FBEE7B1CA8EEDUL),
        ["tall"] = (28000, 0xF960D705C561D255UL, 106, 0xE25E9F373A43EAD1UL),
        ["neighbours"] = (31584, 0xBA49BAB001B9EAC9UL, 182, 0xEB1D08A87A367345UL),
        ["hall"] = (41904, 0xD70DF41D7C109D8DUL, 182, 0x965FF89D480F6CC9UL),
        ["hall_slate_irregular_snow"] = (37328, 0x2797EE3887AB1FCDUL, 122, 0x0BBB3A7107D7538DUL),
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
            _houses.Survey.Refresh(grid, 0f, 0f, View, View);
            _houses.Place.Follow(grid, player, blend);
            _houses.Renderer.DrawShadows(batch, player, 0f, 0f, View, View, in sun);
            _houses.Renderer.Draw(batch, grid, player, 0f, 0f, View, View, 1.3f, night, in sun);
            _houses.Mask.Draw(batch, grid, blend, 0f, 0f, View, View);
        }

        public List<PointLight> Lights(float night)
        {
            List<PointLight> lights = [];
            _houses.Lights.Collect(lights, 0f, 0f, View, View, 1.3f, night);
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
