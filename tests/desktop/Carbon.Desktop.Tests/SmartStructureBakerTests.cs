// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Structures;

namespace Carbon.Desktop.Tests;

public sealed class SmartStructureBakerTests
{
    private static readonly StructureKind[] s_wallTypes =
    [
        StructureKind.WoodWall,
        StructureKind.StoneWall,
        StructureKind.SandstoneWall,
        StructureKind.MetalWall,
    ];

    private static readonly StructureKind[] s_doorTypes =
    [
        StructureKind.WoodDoor,
        StructureKind.StoneDoor,
        StructureKind.MetalDoor,
    ];

    private static readonly StructureKind[] s_floorTypes =
    [
        StructureKind.WoodFloor,
        StructureKind.StoneFloor,
        StructureKind.PlankDeck,
        StructureKind.WoodBridge,
    ];

    [Fact]
    public void IsVerticalDoor_DetectsNorthSouthVsEastWestWalls_AndPreservesExplicitRotation()
    {
        ChunkWorld2D world = CreateWorldWithChunk0();

        // East-West corridor at y=4, door at (5,4)
        world.Buildings.ForcePlaceStructure(4, 4, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(6, 4, StructureKind.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 5, 4, StructureRotation.North).Should().BeFalse();
        SmartStructureBaker.IsVerticalDoor(world, 5, 4, StructureRotation.East).Should().BeFalse("E-W walls snap door horizontally");

        // North-South corridor at x=10, door at (10,5)
        world.Buildings.ForcePlaceStructure(10, 4, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(10, 6, StructureKind.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 10, 5, StructureRotation.North).Should().BeTrue("N-S walls snap door vertically");

        // Four-way junction at (15,15): explicit rotation chooses axis
        world.Buildings.ForcePlaceStructure(14, 15, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(16, 15, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(15, 14, StructureKind.WoodWall);
        world.Buildings.ForcePlaceStructure(15, 16, StructureKind.WoodWall);
        SmartStructureBaker.IsVerticalDoor(world, 15, 15, StructureRotation.North).Should().BeFalse();
        SmartStructureBaker.IsVerticalDoor(world, 15, 15, StructureRotation.East).Should().BeTrue();
    }

    [Fact]
    public void BakeWall_ConnectedNorthSouthPair_SkipsSharedFacadeAndUsesFewerVerticesThanTwoIsolatedWalls()
    {
        ChunkWorld2D isolatedWorld = CreateWorldWithChunk0();
        isolatedWorld.Buildings.ForcePlaceStructure(4, 4, StructureKind.StoneWall);
        ChunkMeshBuilder isolatedBuilder = new();
        SmartStructureBaker.BakeWall(isolatedBuilder, 4, 4, 4 * 32f, 4 * 32f, StructureKind.StoneWall, isolatedWorld, 32f);
        int isolatedVertices = isolatedBuilder.VertexCount;

        ChunkWorld2D connectedWorld = CreateWorldWithChunk0();
        connectedWorld.Buildings.ForcePlaceStructure(4, 4, StructureKind.StoneWall);
        connectedWorld.Buildings.ForcePlaceStructure(4, 5, StructureKind.StoneWall);
        ChunkMeshBuilder connectedNorthBuilder = new();
        SmartStructureBaker.BakeWall(connectedNorthBuilder, 4, 4, 4 * 32f, 4 * 32f, StructureKind.StoneWall, connectedWorld, 32f);

        connectedNorthBuilder.VertexCount.Should().BeLessThan(isolatedVertices,
            "connected northern wall skips the South facade and mid-wall drop shadow");
    }

    [Fact]
    public void ChunkGeometryBaker_DoorOrFurnitureOverFloorBeneath_BakesFloorUnderlay()
    {
        ChunkWorld2D plainWorld = CreateWorldWithChunk0();
        Chunk2D plainChunk = plainWorld.GetOrCreateChunk(0, 0);
        BuildViaService(plainWorld, 5, 5, StructureKind.WoodChest);
        ChunkMeshBuilder plainBuilder = new();
        new ChunkGeometryBaker().Bake(plainBuilder, plainChunk, plainWorld, art: null);

        ChunkWorld2D flooredWorld = CreateWorldWithChunk0();
        Chunk2D flooredChunk = flooredWorld.GetOrCreateChunk(0, 0);
        BuildViaService(flooredWorld, 5, 5, StructureKind.WoodFloor);
        BuildViaService(flooredWorld, 5, 5, StructureKind.WoodChest);
        flooredWorld.Construction.TryGetRecord(5, 5, out StructureRecord rec).Should().BeTrue();
        rec.FloorBeneath.Should().Be(StructureKind.WoodFloor);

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

        foreach (StructureKind wall in s_wallTypes)
        {
            SmartStructureBaker.BakeWall(builder, 6, 6, 192f, 192f, wall, world, 32f);
            builder.VertexCount.Should().BeGreaterThan(0);
            builder.Clear();
        }

        foreach (StructureKind door in s_doorTypes)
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

        foreach (StructureKind floor in s_floorTypes)
        {
            SmartStructureBaker.BakeFloor(builder, 6, 6, 192f, 192f, floor, world, 32f);
            builder.VertexCount.Should().BeGreaterThan(0);
            builder.Clear();
        }
    }

    [Fact]
    public void BakeWoodBridge_MultiWideBridge_OrientsConsistentlyBetweenLeftAndRightColumns()
    {
        ChunkWorld2D world = CreateWorldWithChunk0();
        for (int y = 4; y <= 7; y++)
        {
            for (int x = 4; x <= 5; x++)
            {
                world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBridge);
            }
        }

        // West and East tiles of an interior row of a 2x4 N-S bridge must emit the same vertex count (vertical run)
        ChunkMeshBuilder westTile = new();
        SmartStructureBaker.BakeFloor(westTile, 4, 5, 4 * 32f, 5 * 32f, StructureKind.WoodBridge, world, 32f);
        ChunkMeshBuilder eastTile = new();
        SmartStructureBaker.BakeFloor(eastTile, 5, 5, 5 * 32f, 5 * 32f, StructureKind.WoodBridge, world, 32f);

        // North/South end tiles flanked by a StoneFloor approach must also match orientation with interior tiles
        world.Buildings.ForcePlaceStructure(4, 3, StructureKind.StoneFloor);
        world.Buildings.ForcePlaceStructure(5, 3, StructureKind.StoneFloor);
        ChunkMeshBuilder northEndWest = new();
        SmartStructureBaker.BakeFloor(northEndWest, 4, 4, 4 * 32f, 4 * 32f, StructureKind.WoodBridge, world, 32f);

        westTile.VertexCount.Should().BeGreaterThan(0);
        eastTile.VertexCount.Should().BeGreaterThan(0);
        northEndWest.VertexCount.Should().Be(westTile.VertexCount,
            "the north end tile beside an approach floor must match vertical plank orientation instead of flipping 90 degrees");
    }

    [Fact]
    public void BakeWoodBridge_EastWestRoadBridgeTallyingWaterNorthSouth_OrientsHorizontallyAndPreservesPillarFloor()
    {
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        SkyhavenLayout.MaterializeSkyhaven(world, generator.Structures);

        // West stream road bridge at x=[-12..-11], y=[-1..1] is 2x3 (taller N-S) over N-S ShallowWater with StoneFloor approaches W/E.
        // Its end tiles and center tile must all orient East-West so railings sit on the N/S water edges, never blocking the road.
        ChunkMeshBuilder northCenter = new();
        ChunkMeshBuilder midCenter = new();
        SmartStructureBaker.BakeFloor(northCenter, -12, -1, -12 * 32f, -1 * 32f, StructureKind.WoodBridge, world, 32f);
        SmartStructureBaker.BakeFloor(midCenter, -12, 0, -12 * 32f, 0f, StructureKind.WoodBridge, world, 32f);
        midCenter.VertexCount.Should().BeLessThan(northCenter.VertexCount,
            "E-W road bridge emits railings only on N/S water edges while middle row omits N/S railings");

        // Placing a RoofPillar on top of a WoodBridge preserves WoodBridge orientation and floor underlay
        ChunkWorld2D pillarWorld = CreateWorldWithChunk0();
        for (int x = 4; x <= 7; x++)
        {
            BuildViaService(pillarWorld, x, 5, StructureKind.WoodBridge);
        }

        BuildViaService(pillarWorld, 5, 5, StructureKind.RoofPillar);
        pillarWorld.Construction.TryGetRecord(5, 5, out StructureRecord rec).Should().BeTrue();
        rec.FloorBeneath.Should().Be(StructureKind.WoodBridge);

        ChunkMeshBuilder plainBridge = new();
        ChunkMeshBuilder underPillar = new();
        SmartStructureBaker.BakeFloor(plainBridge, 6, 5, 6 * 32f, 5 * 32f, StructureKind.WoodBridge, pillarWorld, 32f);
        SmartStructureBaker.BakeFloor(underPillar, 5, 5, 5 * 32f, 5 * 32f, StructureKind.WoodBridge, pillarWorld, 32f);
        underPillar.VertexCount.Should().Be(plainBridge.VertexCount);
    }

    [Fact]
    public void ChunkGeometryBaker_SkyhavenNorthBridgeOverWater_EmitsZeroRipplesUnderBridgeTiles()
    {
        SkyhavenGenerator generator = new();
        ChunkWorld2D world = new(generator);
        SkyhavenLayout.MaterializeSkyhaven(world, generator.Structures);

        // North Jade Lake bridge spans (0, -20..-16) on top of ShallowWater
        Chunk2D chunk = world.GetOrCreateChunk(Chunk2D.ToChunkCoord(0), Chunk2D.ToChunkCoord(-18));
        ChunkGeometryBaker baker = new();
        baker.Bake(new ChunkMeshBuilder(), chunk, world, art: null);

        foreach (ChunkTerrainRenderer.RippleSpot spot in baker.Ripples)
        {
            int tx = (int)MathF.Floor(spot.Centre.X / world.TileSize);
            int ty = (int)MathF.Floor(spot.Centre.Y / world.TileSize);
            world.Buildings.TryGetStructure(tx, ty, out _).Should().BeFalse(
                $"covered water tile ({tx},{ty}) under a bridge must not emit ripples or shore foam");
        }
    }

    [Fact]
    public void ChunkGeometryBaker_MultiTileBedOverWoodFloor_DrawsBedAfterSecondTileFloorBeneath()
    {
        string? artRoot = VectorArtValidator.TryFindArtRootDirectory();
        artRoot.Should().NotBeNull();
        VectorArtLibrary art = VectorArtLibrary.LoadFromDirectory(artRoot!);

        ChunkWorld2D world = CreateWorldWithChunk0();
        Chunk2D chunk = world.GetOrCreateChunk(0, 0);

        // Horizontal 2x1 WoodBed (East) over WoodFloor at (5,5) and (6,5) -> pillow falls in second tile (6,5)
        BuildViaService(world, 5, 5, StructureKind.WoodFloor);
        BuildViaService(world, 6, 5, StructureKind.WoodFloor);
        BuildViaService(world, 5, 5, StructureKind.WoodBed, StructureRotation.East);

        // Vertical 1x2 WoodBed (North) over WoodFloor at (5,8) and (5,9) -> blanket falls in second tile (5,9)
        BuildViaService(world, 5, 8, StructureKind.WoodFloor);
        BuildViaService(world, 5, 9, StructureKind.WoodFloor);
        BuildViaService(world, 5, 8, StructureKind.WoodBed, StructureRotation.North);

        ChunkMeshBuilder floorProbe = new();
        SmartStructureBaker.BakeFloor(floorProbe, 6, 5, 6 * 32f, 5 * 32f, StructureKind.WoodFloor, world, 32f);
        HashSet<uint> woodFloorColors = [];
        foreach (VertexColor v in floorProbe.Vertices)
        {
            _ = woodFloorColors.Add(v.Color);
        }

        ChunkMeshBuilder builder = new();
        new ChunkGeometryBaker().Bake(builder, chunk, world, art);

        uint pillowColor = new ColorRgba(0xFA, 0xFA, 0xF9, 255).PackedValue;
        uint blanketColor = new ColorRgba(0x25, 0x63, 0xEB, 255).PackedValue;

        AssertFurnitureDrawnAfterFloorInTile(builder.Vertices, woodFloorColors, pillowColor, tileX: 6, tileY: 5, tileSize: 32f);
        AssertFurnitureDrawnAfterFloorInTile(builder.Vertices, woodFloorColors, blanketColor, tileX: 5, tileY: 9, tileSize: 32f);
    }

    private static void AssertFurnitureDrawnAfterFloorInTile(
        ReadOnlySpan<VertexColor> vertices,
        HashSet<uint> floorColors,
        uint furnitureColor,
        int tileX,
        int tileY,
        float tileSize)
    {
        float minX = tileX * tileSize;
        float maxX = (tileX + 1) * tileSize;
        float minY = tileY * tileSize;
        float maxY = (tileY + 1) * tileSize;

        int lastFloorVertex = -1;
        int firstFurnitureVertex = int.MaxValue;
        int furnitureVertexCount = 0;

        for (int i = 0; i < vertices.Length; i++)
        {
            VertexColor v = vertices[i];
            if (v.Position.X < minX || v.Position.X > maxX || v.Position.Y < minY || v.Position.Y > maxY)
            {
                continue;
            }

            if (floorColors.Contains(v.Color))
            {
                lastFloorVertex = i;
            }
            else if (v.Color == furnitureColor)
            {
                if (i < firstFurnitureVertex)
                {
                    firstFurnitureVertex = i;
                }

                furnitureVertexCount++;
            }
        }

        lastFloorVertex.Should().BeGreaterThanOrEqualTo(0, $"tile ({tileX},{tileY}) must bake its FloorBeneath");
        furnitureVertexCount.Should().BeGreaterThan(0, $"tile ({tileX},{tileY}) must contain the multi-tile bed geometry");
        firstFurnitureVertex.Should().BeGreaterThan(lastFloorVertex,
            $"multi-tile bed art in non-anchor tile ({tileX},{tileY}) must be baked after FloorBeneath so the floor never covers it");
    }

    private static ChunkWorld2D CreateWorldWithChunk0()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _ = world.GetOrCreateChunk(0, 0);
        return world;
    }

    private static void BuildViaService(ChunkWorld2D world, int tx, int ty, StructureKind type, StructureRotation rotation = StructureRotation.North)
    {
        ConstructionEngine service = ConstructionEngine.ForWorld(world, StructureCatalog.LoadEmbedded(), new BuildPermissionTable(), static (_, _) => false);
        BuildActor actor = new(1UL, tx, ty, 3);
        _ = service.PlaceBlueprint(actor, tx, ty, type, rotation);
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
