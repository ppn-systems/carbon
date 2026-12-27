// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Carbon.Maps.Building.Rooms;

namespace Carbon.Maps.Tests;

public sealed class ConstructionPhase3BuildTests
{
    private const ulong OwnerId = 77UL;

    [Fact]
    public void RoomRoleClassifier_ClassifiesEnclosedRooms_ZeroAllocInSteadyState()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        BuildRoom(grid, 0, 0, 5, 5);

        grid.ForcePlaceStructure(2, 2, StructureKind.WoodBed);
        RoomStats bedroom = RoomRoleClassifier.Classify(grid, 1, 1);
        bedroom.IsEnclosed.Should().BeTrue();
        bedroom.Role.Should().Be(RoomRole.Bedroom);

        grid.ForcePlaceStructure(3, 2, StructureKind.Stove);
        RoomRoleClassifier.Classify(grid, 1, 1).Role.Should().Be(RoomRole.Kitchen);

        grid.ForcePlaceStructure(2, 3, StructureKind.Workbench);
        RoomRoleClassifier.Classify(grid, 1, 1).Role.Should().Be(RoomRole.Workshop);

        // Unenclosed / outdoor check (breach a cardinal wall tile, not a diagonal corner).
        grid.TryDemolishStructure(2, 0).Should().BeTrue();
        RoomRoleClassifier.Classify(grid, 1, 1).IsEnclosed.Should().BeFalse();

        // Storeroom test in fresh sealed room.
        BuildingGrid storeroomGrid = new(TestStructures.Shipped, PieceListeners.None);
        BuildRoom(storeroomGrid, 10, 10, 14, 14);
        storeroomGrid.ForcePlaceStructure(11, 11, StructureKind.WoodChest);
        storeroomGrid.ForcePlaceStructure(12, 11, StructureKind.WoodShelf);
        RoomRoleClassifier.Classify(storeroomGrid, 11, 12).Role.Should().Be(RoomRole.Storeroom);

        // Zero-alloc check after warmup.
        AllocationResult alloc = AllocationProbe.Measure(200, warmupIterations: 50, i =>
        {
            _ = RoomRoleClassifier.Classify(storeroomGrid, 11, 12);
        });
        alloc.Bytes.Should().Be(0, "RoomRoleClassifier runs inside server ticks with pooled scratch");
    }

    [Fact]
    public void BridgesAndDefenses_ValidateTerrainBuildOnBridgeAndMatchPassability()
    {
        BuildingGrid grid = new(TestStructures.Shipped, PieceListeners.None);
        SiteBook sites = new();
        RecordBook records = new();
        FakeConstructionEnvironment env = new();
        ConstructionEngine service = new(grid, sites, records, ConstructionFixtures.Catalog, env, new BuildPermissionTable());
        BuildActor actor = new(OwnerId, 1, 0, 3);
        FakeInventory inv = new FakeInventory()
            .With("wood_log", 100)
            .With("stone_chunk", 100)
            .With("iron_ore", 100);

        env.SetBiome(1, 0, BiomeKind.ShallowWater);
        env.SetBiome(2, 0, BiomeKind.DeepOcean);

        // Shallow water allows WoodBridge, rejects WoodWall until bridge is built; DeepOcean rejects WoodBridge.
        service.Placement.Validate(1, 0, StructureKind.WoodBridge, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);
        service.Placement.Validate(2, 0, StructureKind.WoodBridge, StructureRotation.North).Should().Be(BuildOutcomeCode.BlockedByWater);
        service.Placement.Validate(1, 0, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.BlockedByWater);

        service.Sites.PlaceBlueprint(actor, 1, 0, StructureKind.WoodBridge, StructureRotation.North).IsSuccess.Should().BeTrue();
        service.Sites.DeliverMaterials(actor, inv, 1, 0).IsSuccess.Should().BeTrue();
        service.Sites.ApplyConstructionWork(actor, 1, 0, 1_000f).Stage.Should().Be(ConstructionStage.Complete);

        // Now a structure may be constructed right on top of the completed bridge.
        service.Placement.Validate(1, 0, StructureKind.WoodWall, StructureRotation.North).Should().Be(BuildOutcomeCode.Ok);

        // Verify fence, barricade, and spike trap passability / speed / trap damage definitions.
        ConstructionFixtures.Catalog.TryGet(StructureKind.WoodFence, out StructureDefinition fence).Should().BeTrue();
        fence.Passability.Should().Be(StructurePassability.SlowPassThrough);
        fence.CoverFraction.Should().BeGreaterThan(0f);
        fence.CreateTile().IsSolid.Should().BeFalse();

        ConstructionFixtures.Catalog.TryGet(StructureKind.Barricade, out StructureDefinition barricade).Should().BeTrue();
        barricade.Passability.Should().Be(StructurePassability.SlowPassThrough);
        barricade.CoverFraction.Should().BeApproximately(0.55f, 0.01f);
        barricade.CreateTile().IsSolid.Should().BeFalse();

        ConstructionFixtures.Catalog.TryGet(StructureKind.SpikeTrap, out StructureDefinition trap).Should().BeTrue();
        trap.Passability.Should().Be(StructurePassability.Standable);
        trap.TrapDamage.Should().BeGreaterThan(0f);
        trap.CreateTile().IsSolid.Should().BeFalse();
    }

    [Fact]
    public void NoRoofZone_ExcludesRoofedTile_AndSyncsAcrossWirePacketToChunkWorld()
    {
        ProceduralWorldGenerator gen = new(42UL, structures: ConstructionFixtures.Catalog);
        ChunkWorld2D serverWorld = new(gen);
        for (int y = 0; y <= 4; y++)
        {
            for (int x = 0; x <= 4; x++)
            {
                if (x == 0 || x == 4 || y == 0 || y == 4)
                {
                    serverWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodWall);
                }
            }
        }

        serverWorld.Buildings.Roofs.IsRoofedAt(2, 2).Should().BeTrue();
        serverWorld.Buildings.SetNoRoof(2, 2, noRoof: true).Should().BeTrue();
        serverWorld.Buildings.Roofs.IsNoRoofAt(2, 2).Should().BeTrue();
        serverWorld.Buildings.Roofs.IsRoofedAt(2, 2).Should().BeFalse();

        serverWorld.TryGetDelta(0, 0, out ChunkDelta? serverDelta).Should().BeTrue();
        FetchMapChunkReply wire = SentChunk.Of(serverDelta!);
        wire.NoRoofIndices.Length.Should().Be(1);

        ChunkWorld2D clientWorld = new(gen);
        clientWorld.ImportDelta(ChunkDeltaPacketMapper.FromPacket(wire, TestStructures.Shipped));
        clientWorld.Buildings.Roofs.IsNoRoofAt(2, 2).Should().BeTrue();
        clientWorld.Buildings.Roofs.IsRoofedAt(2, 2).Should().BeFalse();
        clientWorld.Buildings.Roofs.IsRoofedAt(1, 1).Should().BeTrue();
    }

    private static void BuildRoom(BuildingGrid grid, int x0, int y0, int x1, int y1)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (x == x0 || x == x1 || y == y0 || y == y1)
                {
                    grid.ForcePlaceStructure(x, y, StructureKind.WoodWall);
                }
            }
        }
    }
}
