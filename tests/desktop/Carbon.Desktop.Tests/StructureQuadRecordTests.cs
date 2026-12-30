// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The quads every structure baker emits (place, size, colour and order) for each kind, rotation and pattern of
/// neighbours. Each entry is the vertex count and a hash over every vertex of all the cases of one group. A change of
/// the look changes the entry of the group it touches: copy the new value from the failure.
/// </summary>
public sealed class StructureQuadRecordTests
{
    private const float Tile = 32f;

    private static readonly (int X, int Y)[] s_places = [(4, 4), (5, 4), (9, 13), (-7, -3)];
    private static readonly (int X, int Y)[] s_sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private static readonly StructureKind[] s_walls = [StructureKind.WoodWall, StructureKind.StoneWall, StructureKind.SandstoneWall, StructureKind.MetalWall];
    private static readonly StructureKind[] s_doors = [StructureKind.WoodDoor, StructureKind.StoneDoor, StructureKind.MetalDoor];
    private static readonly StructureRotation[] s_rotations =
        [StructureRotation.North, StructureRotation.East, StructureRotation.South, StructureRotation.West];

    private static readonly Dictionary<string, string> s_record = new(StringComparer.Ordinal)
    {
        ["wall WoodWall"] = "3392 7B789EC23A48C502",
        ["wall StoneWall"] = "4352 93232C3C4D8A19B4",
        ["wall SandstoneWall"] = "4352 4916B5C4BEDB7EE6",
        ["wall MetalWall"] = "3456 7861AA121B3CD8A0",
        ["door WoodDoor North"] = "2784 DF98070E502456B4",
        ["ghost WoodDoor North"] = "2784 3F2D961D0F9EEAE8",
        ["door WoodDoor East"] = "2728 D03E74FF148B46DE",
        ["ghost WoodDoor East"] = "2728 AC62F5F03A47BA52",
        ["door WoodDoor South"] = "2784 4A0F2979ADAB77B9",
        ["ghost WoodDoor South"] = "2784 64ECB6BBF530A57F",
        ["door WoodDoor West"] = "2728 60BC4F3ADB2FCB25",
        ["ghost WoodDoor West"] = "2728 89593545799AA0E4",
        ["door StoneDoor North"] = "2784 1F37DFCD35ABA636",
        ["ghost StoneDoor North"] = "2784 E996A8EC3260CA2C",
        ["door StoneDoor East"] = "2728 C10E19795086004D",
        ["ghost StoneDoor East"] = "2728 D922C84D59FF4535",
        ["door StoneDoor South"] = "2784 70364494BD183AB8",
        ["ghost StoneDoor South"] = "2784 940F7FDD32E08494",
        ["door StoneDoor West"] = "2728 90818D9041E6FFC5",
        ["ghost StoneDoor West"] = "2728 4739FA28E526A58B",
        ["door MetalDoor North"] = "2784 E47EDDF970164C2D",
        ["ghost MetalDoor North"] = "2784 B0AF4AC18315A7D6",
        ["door MetalDoor East"] = "2728 49179C220BCFB7A9",
        ["ghost MetalDoor East"] = "2728 953A46FDC7ED5741",
        ["door MetalDoor South"] = "2784 182E2A363B405094",
        ["ghost MetalDoor South"] = "2784 DA5ECADBBF36F2FB",
        ["door MetalDoor West"] = "2728 74FC1BC3E9E00EA7",
        ["ghost MetalDoor West"] = "2728 649068C86551C827",
        ["floor WoodFloor"] = "14976 08877A4D63760DA3",
        ["floor PlankDeck"] = "18432 62466D20DA973949",
        ["floor StoneFloor"] = "13440 819EF5BD39CACD9E",
        ["paving on LushPlains"] = "217580 176D0B537EE4E00C",
        ["paving on MistySwamp"] = "217456 BB99F6CF4CADF133",
        ["paving on DuneDesert"] = "45576 C3CE00462B42C5AD",
        ["paving edges"] = "60048 0192D8B178BEF865",
        ["bridge sides"] = "163840 7E19FE43167ED803",
        ["bridge runs"] = "14776 4FB5B466819E27E0",
        ["bridge under buildings"] = "2656 B41076FF40199358",
        ["double chest"] = "272 BC5D904EAA29A813",
        ["contact shade"] = "32 1E2758DF0FD7813D",
        ["tile wall"] = "5004 6E2E4F06AB631329",
        ["tile door"] = "4124 776FA8EE8C7B264C",
        ["tile open door"] = "3796 E48448994EC7F636",
        ["tile floor"] = "2028 1F0BC1CF9841F787",
        ["tile pillar"] = "3180 2BBEF279BC89EDED",
        ["tile station"] = "3148 64BC9917608D8277",
        ["tile furniture"] = "3148 9239BC40EBEA8BAC",
        ["tile rug"] = "3068 2A13E10F10D663D6",
        ["tile chest"] = "3436 26193C774DFE7EB6",
        ["tile balloon"] = "2976 53A811D1E568FDBF",
        ["tile ruin"] = "3036 8BDB43E0535B1C12",
    };

    [Fact]
    public void Bakers_EveryKindRotationAndNeighbourPattern_EmitTheRecordedQuads()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        RecordWalls(actual);
        RecordDoors(actual);
        RecordFloors(actual);
        RecordPaving(actual);
        RecordBridges(actual);
        RecordChestsAndShade(actual);
        RecordTiles(actual);

        actual.Should().BeEquivalentTo(s_record);
    }

    private static void RecordWalls(Dictionary<string, string> record)
    {
        ChunkWorld2D world = Ground(BiomeKind.LushPlains);
        StructureKind?[] neighbours = [StructureKind.WoodWall, StructureKind.WoodDoor, StructureKind.RoofPillar];
        foreach (StructureKind wall in s_walls)
        {
            using Quads quads = new();
            foreach ((int x, int y) in s_places)
            {
                for (int mask = 0; mask < 16; mask++)
                {
                    PlaceSides(world, x, y, mask, neighbours[mask % neighbours.Length]!.Value);
                    ChunkMeshBuilder builder = new();
                    BakeWall(builder, x, y, x * Tile, y * Tile, wall, world, mask == 5 ? 48f : Tile);
                    quads.Add(builder);
                    ClearSides(world, x, y);
                }
            }

            record[$"wall {wall}"] = quads.Finish();
        }
    }

    private static void RecordDoors(Dictionary<string, string> record)
    {
        ChunkWorld2D world = Ground(BiomeKind.LushPlains);
        using GeometryCapture capture = new();
        foreach (StructureKind door in s_doors)
        {
            foreach (StructureRotation rotation in s_rotations)
            {
                using Quads baked = new();
                using Quads ghost = new();
                foreach (bool sites in (bool[])[false, true])
                {
                    for (int mask = 0; mask < 16; mask++)
                    {
                        if (sites)
                        {
                            SiteSides(world, 4, 4, mask);
                        }
                        else
                        {
                            PlaceSides(world, 4, 4, mask, StructureKind.StoneWall);
                        }

                        foreach (DoorState state in (DoorState[])[DoorState.Closed, DoorState.Open])
                        {
                            StructureTile tile = StructureTile.CreateDoor(door, StructureMaterial.Wood).WithDoorState(state);
                            ChunkMeshBuilder builder = new();
                            BakeDoor(builder, 4, 4, 4 * Tile, 4 * Tile, in tile, rotation, world, Tile);
                            baked.Add(builder);

                            byte alpha = mask % 3 == 0 ? (byte)255 : mask % 3 == 1 ? (byte)130 : (byte)90;
                            ghost.Add(capture.Draw(batch =>
                                DrawDoorPreview(batch, world, door, 4, 4, rotation, Tile, state == DoorState.Open, alpha)));
                        }

                        ClearSides(world, 4, 4);
                    }
                }

                record[$"door {door} {rotation}"] = baked.Finish();
                record[$"ghost {door} {rotation}"] = ghost.Finish();
            }
        }
    }

    private static void RecordFloors(Dictionary<string, string> record)
    {
        ChunkWorld2D world = Ground(BiomeKind.DuneDesert);
        foreach (StructureKind floor in (StructureKind[])[StructureKind.WoodFloor, StructureKind.PlankDeck, StructureKind.StoneFloor])
        {
            using Quads quads = new();
            foreach ((int x, int y) in s_places)
            {
                for (int mask = 0; mask < 16; mask++)
                {
                    for (int flavour = 0; flavour < 3; flavour++)
                    {
                        FloorSides(world, x, y, mask, flavour);
                        ChunkMeshBuilder builder = new();
                        BakeFloor(builder, x, y, x * Tile, y * Tile, floor, world, Tile);
                        quads.Add(builder);
                        ClearSides(world, x, y);
                    }
                }
            }

            record[$"floor {floor}"] = quads.Finish();
        }
    }

    // Slabs, their cracks and moss over many tiles of dry, green and wet ground, and every mix of floor, grass and
    // bare ground around a paved tile.
    private static void RecordPaving(Dictionary<string, string> record)
    {
        foreach (BiomeKind ground in (BiomeKind[])[BiomeKind.LushPlains, BiomeKind.MistySwamp, BiomeKind.DuneDesert])
        {
            ChunkWorld2D world = Ground(ground);
            using Quads quads = new();
            for (int y = -8; y < 16; y++)
            {
                for (int x = -8; x < 16; x++)
                {
                    ChunkMeshBuilder builder = new();
                    BakeFloor(builder, x, y, x * Tile, y * Tile, StructureKind.StoneFloor, world, Tile);
                    quads.Add(builder);
                }
            }

            record[$"paving on {ground}"] = quads.Finish();
        }

        ChunkWorld2D mixed = Ground(BiomeKind.DuneDesert);
        using Quads edges = new();
        foreach ((int x, int y) in s_places)
        {
            for (int pattern = 0; pattern < 81; pattern++)
            {
                int rest = pattern;
                foreach ((int dx, int dy) in s_sides)
                {
                    if (rest % 3 == 1)
                    {
                        Place(mixed, x + dx, y + dy, StructureKind.StoneFloor);
                    }

                    Paint(mixed, x + dx, y + dy, rest % 3 == 2 ? BiomeKind.Savanna : BiomeKind.DuneDesert);
                    rest /= 3;
                }

                ChunkMeshBuilder builder = new();
                BakeFloor(builder, x, y, x * Tile, y * Tile, StructureKind.StoneFloor, mixed, Tile);
                edges.Add(builder);
                ClearSides(mixed, x, y);
            }
        }

        record["paving edges"] = edges.Finish();
    }

    // Each side of a bridge tile is water, bridge, floor or land; then long runs, and a run under a building.
    private static void RecordBridges(Dictionary<string, string> record)
    {
        ChunkWorld2D world = Ground(BiomeKind.ShallowWater);
        using Quads sides = new();
        foreach ((int x, int y) in s_places)
        {
            for (int pattern = 0; pattern < 256; pattern++)
            {
                int rest = pattern;
                foreach ((int dx, int dy) in s_sides)
                {
                    switch (rest % 4)
                    {
                        case 1:
                            Place(world, x + dx, y + dy, StructureKind.WoodBridge);
                            break;
                        case 2:
                            Place(world, x + dx, y + dy, StructureKind.StoneFloor);
                            break;
                        case 3:
                            Paint(world, x + dx, y + dy, BiomeKind.BeachSand);
                            break;
                        default:
                            break;
                    }

                    rest /= 4;
                }

                ChunkMeshBuilder builder = new();
                BakeFloor(builder, x, y, x * Tile, y * Tile, StructureKind.WoodBridge, world, Tile);
                sides.Add(builder);
                ClearSides(world, x, y);
                foreach ((int dx, int dy) in s_sides)
                {
                    Paint(world, x + dx, y + dy, BiomeKind.ShallowWater);
                }
            }
        }

        record["bridge sides"] = sides.Finish();

        using Quads runs = new();
        for (int length = 1; length <= 19; length++)
        {
            foreach ((int dx, int dy) in s_sides)
            {
                for (int step = 1; step <= length; step++)
                {
                    Place(world, 4 + (dx * step), 4 + (dy * step), StructureKind.WoodBridge);
                }

                // Land past the end, or across the run, decides where the run leads.
                Paint(world, 4 + (dx * (length + 1)), 4 + (dy * (length + 1)), length % 2 == 0 ? BiomeKind.LushPlains : BiomeKind.SkyAbyss);
                Paint(world, 4 + dy, 4 + dx, length % 3 == 0 ? BiomeKind.LushPlains : BiomeKind.ShallowWater);
                ChunkMeshBuilder builder = new();
                BakeFloor(builder, 4, 4, 4 * Tile, 4 * Tile, StructureKind.WoodBridge, world, Tile);
                runs.Add(builder);
                Paint(world, 4 + (dx * (length + 1)), 4 + (dy * (length + 1)), BiomeKind.ShallowWater);
                Paint(world, 4 + dy, 4 + dx, BiomeKind.ShallowWater);
                for (int step = 1; step <= length; step++)
                {
                    Clear(world, 4 + (dx * step), 4 + (dy * step));
                }
            }
        }

        record["bridge runs"] = runs.Finish();

        using Quads under = new();
        for (int mask = 0; mask < 16; mask++)
        {
            for (int side = 0; side < s_sides.Length; side++)
            {
                if ((mask & (1 << side)) != 0)
                {
                    (int nx, int ny) = (4 + s_sides[side].X, 4 + s_sides[side].Y);
                    Place(world, nx, ny, StructureKind.RoofPillar);
                    world.Records.SetRecord(nx, ny, new StructureRecord(1UL, 0, 0, StructureRotation.North, StructureKind.WoodBridge));
                }
            }

            ChunkMeshBuilder builder = new();
            BakeFloor(builder, 4, 4, 4 * Tile, 4 * Tile, StructureKind.WoodBridge, world, Tile);
            under.Add(builder);
            ClearSides(world, 4, 4);
        }

        record["bridge under buildings"] = under.Finish();
    }

    private static void RecordChestsAndShade(Dictionary<string, string> record)
    {
        using Quads chests = new();
        foreach (ChestHalfKind half in Enum.GetValues<ChestHalfKind>())
        {
            ChunkMeshBuilder builder = new();
            BakeDoubleChestHalf(builder, 3 * Tile, 7 * Tile, Tile, half);
            chests.Add(builder);
        }

        record["double chest"] = chests.Finish();

        using Quads shade = new();
        foreach ((int wide, int high) in ((int, int)[])[(1, 1), (2, 1), (1, 2), (3, 2)])
        {
            ChunkMeshBuilder builder = new();
            BakeContactShade(builder, 3 * Tile, 7 * Tile, Tile, wide, high);
            shade.Add(builder);
        }

        record["contact shade"] = shade.Finish();
    }

    // The two passes over a tile: which baker a kind gets, the floor beneath, the anchor of multi-tile art, the open
    // art, the pair of chests and the shade under a roof.
    private static void RecordTiles(Dictionary<string, string> record)
    {
        IVectorArtLibrary art = Art();
        (string Name, StructureTile Tile)[] tiles =
        [
            ("wall", StructureTile.CreateWall(StructureKind.StoneWall, StructureMaterial.Stone)),
            ("door", StructureTile.CreateDoor(StructureKind.WoodDoor, StructureMaterial.Wood)),
            ("open door", StructureTile.CreateDoor(StructureKind.WoodDoor, StructureMaterial.Wood).WithDoorState(DoorState.Open)),
            ("floor", StructureTile.CreateFloor(StructureKind.WoodFloor, StructureMaterial.Wood)),
            ("pillar", StructureTile.CreatePillar(StructureMaterial.Stone)),
            ("station", StructureTile.CreateStation(StructureKind.Workbench, StructureMaterial.Wood)),
            ("furniture", StructureTile.CreateFurniture(StructureKind.WoodBed, StructureMaterial.Wood)),
            ("rug", StructureTile.CreateFurniture(StructureKind.RugSmall, StructureMaterial.Wood)),
            ("chest", StructureTile.CreateFurniture(StructureKind.WoodChest, StructureMaterial.Wood)),
            ("balloon", StructureTile.CreateStation(StructureKind.AirshipBalloon, StructureMaterial.Wood)),
            ("ruin", StructureTile.CreateStation(StructureKind.Workbench, StructureMaterial.Wood, durability: 10f).ApplyDamage(20f)),
        ];

        foreach ((string name, StructureTile tile) in tiles)
        {
            ChunkWorld2D world = Ground(BiomeKind.LushPlains);
            using Quads quads = new();
            foreach (StructureRotation rotation in s_rotations)
            {
                foreach (StructureKind beneath in (StructureKind[])[StructureKind.None, StructureKind.StoneFloor])
                {
                    for (byte offset = 0; offset < 2; offset++)
                    {
                        world.Buildings.PlaceStructure(4, 4, in tile);
                        world.Records.SetRecord(4, 4, new StructureRecord(1UL, offset, 0, rotation, beneath));
                        quads.Add(Bake(world, art, 4, 4));
                        Clear(world, 4, 4);
                    }
                }
            }

            // Without a record, beside a chest and under a roof.
            world.Buildings.PlaceStructure(4, 4, in tile);
            quads.Add(Bake(world, art, 4, 4));
            foreach ((int dx, int dy) in s_sides)
            {
                world.Buildings.PlaceStructure(4 + dx, 4 + dy, StructureTile.CreateFurniture(StructureKind.WoodChest, StructureMaterial.Wood));
                quads.Add(Bake(world, art, 4, 4));
                Clear(world, 4 + dx, 4 + dy);
            }

            for (int x = 2; x <= 6; x++)
            {
                Place(world, x, 2, StructureKind.StoneWall);
                Place(world, x, 6, StructureKind.StoneWall);
                Place(world, 2, x, StructureKind.StoneWall);
                Place(world, 6, x, StructureKind.StoneWall);
            }

            world.Buildings.Roofs.IsRoofedAt(4, 4).Should().BeTrue("the record has to hold the shade under a roof");
            quads.Add(Bake(world, art, 4, 4));
            record[$"tile {name}"] = quads.Finish();
        }
    }

    // ---- The code under record ----
    private static void BakeWall(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, StructureKind type, ChunkWorld2D world, float s) =>
        WallBaker.Bake(builder, wtx, wty, x, y, type, world, s);

    private static void BakeDoor(
        ChunkMeshBuilder builder, int wtx, int wty, float x, float y, in StructureTile tile, StructureRotation rotation, ChunkWorld2D world, float s) =>
        DoorBaker.Bake(builder, wtx, wty, x, y, in tile, rotation, world, s);

    private static void DrawDoorPreview(
        Carbon.Graphics.Batching.Geometry.GeometryBatch batch,
        ChunkWorld2D world,
        StructureKind type,
        int x,
        int y,
        StructureRotation rotation,
        float s,
        bool isOpen,
        byte alpha) =>
        DoorBaker.DrawDoorPreview(batch, world, type, x, y, rotation, s, isOpen, alpha);

    private static void BakeFloor(ChunkMeshBuilder builder, int wtx, int wty, float x, float y, StructureKind type, ChunkWorld2D world, float s) =>
        FloorBaker.Bake(builder, wtx, wty, x, y, type, world, s);

    private static void BakeDoubleChestHalf(ChunkMeshBuilder builder, float x, float y, float s, ChestHalfKind half) =>
        DoubleChestBaker.BakeHalf(builder, x, y, s, half);

    private static void BakeContactShade(ChunkMeshBuilder builder, float x, float y, float s, int wide, int high)
    {
        ContactShadeBaker.Foot foot = ContactShadeBaker.Whole(x, y, s, wide, high);
        ContactShadeBaker.Bake(builder, in foot, s);
    }

    private static ChunkMeshBuilder Bake(ChunkWorld2D world, IVectorArtLibrary art, int x, int y)
    {
        ChunkMeshBuilder builder = new();
        StructureTileBaker.BakeFloors(builder, x, y, x * Tile, y * Tile, world, Tile);
        StructureTileBaker.BakeStructures(builder, x, y, x * Tile, y * Tile, world, Tile, art);
        return builder;
    }

    // ---- The world around a tile ----
    private static ChunkWorld2D Ground(BiomeKind biome)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        for (int y = -24; y < 32; y++)
        {
            for (int x = -24; x < 32; x++)
            {
                Paint(world, x, y, biome);
            }
        }

        return world;
    }

    private static void Paint(ChunkWorld2D world, int x, int y, BiomeKind biome) =>
        world.LayTile(x, y, new MapTile(biome, 0.5f, 0.5f, 0.5f, false, 0));

    private static void Place(ChunkWorld2D world, int x, int y, StructureKind kind) => world.Buildings.ForcePlaceStructure(x, y, kind);

    private static void Clear(ChunkWorld2D world, int x, int y)
    {
        _ = world.Buildings.TryDemolishStructure(x, y);
        world.Records.RemoveRecord(x, y);
        _ = world.SiteBook.ForgetSite(x, y);
    }

    private static void ClearSides(ChunkWorld2D world, int x, int y)
    {
        foreach ((int dx, int dy) in s_sides)
        {
            Clear(world, x + dx, y + dy);
        }
    }

    private static void PlaceSides(ChunkWorld2D world, int x, int y, int mask, StructureKind kind)
    {
        for (int side = 0; side < s_sides.Length; side++)
        {
            if ((mask & (1 << side)) != 0)
            {
                Place(world, x + s_sides[side].X, y + s_sides[side].Y, kind);
            }
        }
    }

    private static void SiteSides(ChunkWorld2D world, int x, int y, int mask)
    {
        StructureKind[] kinds = [StructureKind.WoodWall, StructureKind.StoneDoor, StructureKind.RoofPillar, StructureKind.MetalWall];
        for (int side = 0; side < s_sides.Length; side++)
        {
            if ((mask & (1 << side)) != 0)
            {
                world.SiteBook.ImportSite(
                    kinds[side], StructureRotation.North, Footprint.Tile(x + s_sides[side].X, y + s_sides[side].Y), ConstructionStage.Frame, 1f);
            }
        }
    }

    // A side continues a floor as a floor, as a wall, or as something that stands on a floor.
    private static void FloorSides(ChunkWorld2D world, int x, int y, int mask, int flavour)
    {
        for (int side = 0; side < s_sides.Length; side++)
        {
            if ((mask & (1 << side)) == 0)
            {
                continue;
            }

            (int nx, int ny) = (x + s_sides[side].X, y + s_sides[side].Y);
            Place(world, nx, ny, flavour == 0 ? StructureKind.WoodFloor : flavour == 1 ? StructureKind.WoodWall : StructureKind.Campfire);
            if (flavour == 2)
            {
                world.Records.SetRecord(nx, ny, new StructureRecord(1UL, 0, 0, StructureRotation.North, StructureKind.StoneFloor));
            }
        }
    }

    // One shape per kind of structure, of a made-up look, so the record does not follow the art files.
    private static IVectorArtLibrary Art()
    {
        IVectorArtLibrary art = Substitute.For<IVectorArtLibrary>();
        _ = art.TryGetStructure(Arg.Any<byte>(), out Arg.Any<CompiledStructureArt?>()).Returns(call =>
        {
            byte kind = call.ArgAt<byte>(0);
            bool wide = kind is (byte)StructureKind.Workbench or (byte)StructureKind.WoodBed;
            call[1] = new CompiledStructureArt(
                kind,
                "made_up",
                "Made up",
                [Square(new ColorRgba(kind, 10, 20, 255))],
                [Square(new ColorRgba(kind, 200, 20, 255))],
                footprintWidth: wide ? 2 : 1);
            return true;
        });
        return art;
    }

    private static CompiledVectorShape Square(ColorRgba color) => new(
        VectorShapeKind.Rect,
        default,
        default,
        new Vector2(3f, 5f),
        new Vector2(20f, 11f),
        0f,
        0f,
        color,
        false,
        default,
        0f,
        null);

    private sealed class Quads : IDisposable
    {
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private int _vertices;

        public void Add(ChunkMeshBuilder builder)
        {
            foreach (GroundVertex v in builder.Vertices)
            {
                this.Append(v.Position, v.Color);
            }

            this.EndCase(builder.Vertices.Length);
        }

        public void Add(IReadOnlyList<VertexColor> vertices)
        {
            foreach (VertexColor v in vertices)
            {
                this.Append(v.Position, v.Color);
            }

            this.EndCase(vertices.Count);
        }

        public string Finish()
        {
            byte[] hash = _hash.GetHashAndReset();
            return string.Create(CultureInfo.InvariantCulture, $"{_vertices} {Convert.ToHexString(hash, 0, 8)}");
        }

        public void Dispose() => _hash.Dispose();

        private void Append(Vector2 position, uint color)
        {
            Span<byte> bytes = stackalloc byte[12];
            _ = BitConverter.TryWriteBytes(bytes, position.X);
            _ = BitConverter.TryWriteBytes(bytes[4..], position.Y);
            _ = BitConverter.TryWriteBytes(bytes[8..], color);
            _hash.AppendData(bytes);
        }

        // Ends a case, so quads cannot move from one case to the next unseen.
        private void EndCase(int vertices)
        {
            _hash.AppendData([0xFF]);
            _vertices += vertices;
        }
    }
}
