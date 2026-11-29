// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.World;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SmartStructureBakerTests
{
    private static readonly StructureType[] s_wallTypes =
    [
        StructureType.WoodWall,
        StructureType.StoneWall,
        StructureType.SandstoneWall,
        StructureType.MetalWall,
    ];

    private static readonly StructureType[] s_doorTypes =
    [
        StructureType.WoodDoor,
        StructureType.StoneDoor,
        StructureType.MetalDoor,
    ];

    private static readonly StructureType[] s_floorTypes =
    [
        StructureType.WoodFloor,
        StructureType.StoneFloor,
        StructureType.PlankDeck,
        StructureType.WoodBridge,
    ];

    [Fact]
    public void IsVerticalDoor_DetectsNorthSouthVsEastWestWalls_AndPreservesExplicitRotation()
    {
        ChunkWorld2D world = CreateWorldWithChunk0();

        // East-West corridor at y=4, door at (5,4)
        world.Buildings.ForcePlaceStructure(4, 4, StructureType.WoodWall);
        world.Buildings.ForcePlaceStructure(6, 4, StructureType.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 5, 4, StructureRotation.North).Should().BeFalse();
        SmartStructureBaker.IsVerticalDoor(world, 5, 4, StructureRotation.East).Should().BeFalse("E-W walls snap door horizontally");

        // North-South corridor at x=10, door at (10,5)
        world.Buildings.ForcePlaceStructure(10, 4, StructureType.WoodWall);
        world.Buildings.ForcePlaceStructure(10, 6, StructureType.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 10, 5, StructureRotation.North).Should().BeTrue("N-S walls snap door vertically");

        // Four-way junction at (15,15): explicit rotation chooses axis
        world.Buildings.ForcePlaceStructure(14, 15, StructureType.WoodWall);
        world.Buildings.ForcePlaceStructure(16, 15, StructureType.WoodWall);
        world.Buildings.ForcePlaceStructure(15, 14, StructureType.WoodWall);
        world.Buildings.ForcePlaceStructure(15, 16, StructureType.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 15, 15, StructureRotation.North).Should().BeFalse();
        SmartStructureBaker.IsVerticalDoor(world, 15, 15, StructureRotation.East).Should().BeTrue();
    }

    [Fact]
    public void BakeWall_ConnectedNorthSouthPair_SkipsSharedFacadeAndUsesFewerVerticesThanTwoIsolatedWalls()
    {
        ChunkWorld2D isolatedWorld = CreateWorldWithChunk0();
        isolatedWorld.Buildings.ForcePlaceStructure(4, 4, StructureType.StoneWall);
        ChunkMeshBuilder isolatedBuilder = new();
        SmartStructureBaker.BakeWall(isolatedBuilder, 4, 4, 4 * 32f, 4 * 32f, StructureType.StoneWall, isolatedWorld, 32f);
        int isolatedVertices = isolatedBuilder.VertexCount;

        ChunkWorld2D connectedWorld = CreateWorldWithChunk0();
        connectedWorld.Buildings.ForcePlaceStructure(4, 4, StructureType.StoneWall);
        connectedWorld.Buildings.ForcePlaceStructure(4, 5, StructureType.StoneWall);
        ChunkMeshBuilder connectedNorthBuilder = new();
        SmartStructureBaker.BakeWall(connectedNorthBuilder, 4, 4, 4 * 32f, 4 * 32f, StructureType.StoneWall, connectedWorld, 32f);

        connectedNorthBuilder.VertexCount.Should().BeLessThan(isolatedVertices,
            "connected northern wall skips the South facade and mid-wall drop shadow");
    }

    [Fact]
    public void ChunkGeometryBaker_DoorOrFurnitureOverFloorBeneath_BakesFloorUnderlay()
    {
        ChunkWorld2D plainWorld = CreateWorldWithChunk0();
        Chunk2D plainChunk = plainWorld.GetOrCreateChunk(0, 0);
        BuildViaService(plainWorld, 5, 5, StructureType.WoodChest);
        ChunkMeshBuilder plainBuilder = new();
        new ChunkGeometryBaker().Bake(plainBuilder, plainChunk, plainWorld, art: null);

        ChunkWorld2D flooredWorld = CreateWorldWithChunk0();
        Chunk2D flooredChunk = flooredWorld.GetOrCreateChunk(0, 0);
        BuildViaService(flooredWorld, 5, 5, StructureType.WoodFloor);
        BuildViaService(flooredWorld, 5, 5, StructureType.WoodChest);
        flooredWorld.Construction.TryGetRecord(5, 5, out StructureRecord rec).Should().BeTrue();
        rec.FloorBeneath.Should().Be(StructureType.WoodFloor);

        ChunkMeshBuilder flooredBuilder = new();
        new ChunkGeometryBaker().Bake(flooredBuilder, flooredChunk, flooredWorld, art: null);

        flooredBuilder.VertexCount.Should().BeGreaterThan(plainBuilder.VertexCount,
            "structures placed over a floor must bake the underlying FloorBeneath");
    }

    [Fact]
    public void SmartStructureBaker_AllWallsDoorsAndFloors_BakeCleanly()
    {
        ChunkWorld2D world = CreateWorldWithChunk0();
        ChunkMeshBuilder builder = new();

        foreach (StructureType wall in s_wallTypes)
        {
            SmartStructureBaker.BakeWall(builder, 6, 6, 192f, 192f, wall, world, 32f);
            builder.VertexCount.Should().BeGreaterThan(0);
            builder.Clear();
        }

        foreach (StructureType door in s_doorTypes)
        {
            StructureTile closed = StructureTile.CreateDoor(door, StructureMaterial.Wood, 100f, 1);
            StructureTile open = closed.WithDoorState(DoorState.Open);
            SmartStructureBaker.BakeDoor(builder, 6, 6, 192f, 192f, in closed, StructureRotation.North, world, 32f);
            SmartStructureBaker.BakeDoor(builder, 6, 6, 192f, 192f, in closed, StructureRotation.East, world, 32f);
            SmartStructureBaker.BakeDoor(builder, 6, 6, 192f, 192f, in open, StructureRotation.South, world, 32f);
            SmartStructureBaker.BakeDoor(builder, 6, 6, 192f, 192f, in open, StructureRotation.West, world, 32f);
            builder.VertexCount.Should().BeGreaterThan(0);
            builder.Clear();
        }

        foreach (StructureType floor in s_floorTypes)
        {
            SmartStructureBaker.BakeFloor(builder, 6, 6, 192f, 192f, floor, world, 32f);
            builder.VertexCount.Should().BeGreaterThan(0);
            builder.Clear();
        }
    }

    private static ChunkWorld2D CreateWorldWithChunk0()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.GetOrCreateChunk(0, 0);
        return world;
    }

    private static void BuildViaService(ChunkWorld2D world, int tx, int ty, StructureType type)
    {
        ConstructionEngine service = ConstructionEngine.ForWorld(world, StructureCatalog.LoadEmbedded(), new BuildPermissionTable(), static (_, _) => false);
        BuildActor actor = new(1UL, tx, ty, 3);
        _ = service.PlaceBlueprint(actor, tx, ty, type, StructureRotation.North);
        _ = service.DeliverMaterials(actor, new UnlimitedMaterials(), tx, ty);
        _ = service.ApplyConstructionWork(actor, tx, ty, 10_000f);
    }

    private sealed class UnlimitedMaterials : IMaterialSource, IMaterialSink
    {
        private readonly Dictionary<string, int> _refunds = new(StringComparer.Ordinal);

        public int CountOf(string itemId) => 999;

        public int Take(string itemId, int quantity) => quantity;

        public void Add(string itemId, int quantity) => _refunds[itemId] = _refunds.GetValueOrDefault(itemId) + quantity;
    }
}
