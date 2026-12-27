// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ConstructionPhase2BuildTests
{
    private const ulong OwnerId = 10UL;
    private const ulong StrangerId = 20UL;

    private readonly BuildingGrid _grid = new(TestStructures.Shipped, PieceListeners.None);
    private readonly SiteBook _sites = new();
    private readonly RecordBook _records = new();
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly BuildPermissionTable _permissions = new();
    private readonly ConstructionEngine _service;

    public ConstructionPhase2BuildTests() =>
        _service = new ConstructionEngine(_grid, _sites, _records, ConstructionFixtures.Catalog, _environment, _permissions);

    private static BuildActor Owner(int x = 0, int y = 0, byte toolTier = 3) => new(OwnerId, x, y, toolTier);

    private static BuildActor Stranger(int x = 0, int y = 0) => new(StrangerId, x, y, 3);

    private static FakeInventory RichInventory() => new FakeInventory()
        .With("wood_log", 200)
        .With("wood_plank", 200)
        .With("stone_chunk", 200)
        .With("stone_brick", 200)
        .With("iron_ore", 200)
        .With("iron_ingot", 200);

    [Fact]
    public void ReplaceInPlace_WoodWallToStoneWall_PreservesRoofAndRefundsOldMaterials()
    {
        FakeInventory materials = RichInventory();
        // Build a 3x3 enclosed room centered at (2, 2).
        for (int y = 1; y <= 3; y++)
        {
            for (int x = 1; x <= 3; x++)
            {
                if (x == 2 && y == 2)
                {
                    continue;
                }

                this.BuildComplete(x, y, StructureKind.WoodWall, materials);
            }
        }

        _grid.Roofs.IsRoofedAt(2, 2).Should().BeTrue("a 3x3 enclosed room is roofed");

        // Place StoneWall directly on top of the WoodWall at (2, 1).
        BuildMutationOutcome placed = _service.Sites.PlaceBlueprint(Owner(2, 2), 2, 1, StructureKind.StoneWall, StructureRotation.North);
        placed.Code.Should().Be(BuildOutcomeCode.Ok);
        _sites.TryGetSiteAt(2, 1, out _, out _, out ConstructionSite site).Should().BeTrue();
        site.IsReplacement.Should().BeTrue();

        // While the blueprint/frame is in progress, the old wall remains intact and the room stays roofed.
        _grid.TryGetStructure(2, 1, out StructureTile during).Should().BeTrue();
        during.Type.Should().Be(StructureKind.WoodWall);
        _grid.Roofs.IsRoofedAt(2, 2).Should().BeTrue();

        _service.Sites.DeliverMaterials(Owner(2, 2), materials, 2, 1).IsSuccess.Should().BeTrue();
        int logsBefore = materials.CountOf("wood_log");
        BuildMutationOutcome done = _service.Sites.ApplyConstructionWork(Owner(2, 2), 2, 1, 1_000f, materials);

        done.Stage.Should().Be(ConstructionStage.Complete);
        _grid.TryGetStructure(2, 1, out StructureTile replaced).Should().BeTrue();
        replaced.Type.Should().Be(StructureKind.StoneWall);
        _grid.Roofs.IsRoofedAt(2, 2).Should().BeTrue("replacing a wall keeps the room sealed and roofed");
        materials.CountOf("wood_log").Should().Be(logsBefore + 2, "75% of 3 wood_log (floored to 2) from the replaced wood wall is refunded");
    }

    [Fact]
    public void ReplaceInPlace_DoorOverWall_PreservesRoofAndBlocksUnauthorized()
    {
        FakeInventory materials = RichInventory();
        for (int y = 1; y <= 3; y++)
        {
            for (int x = 1; x <= 3; x++)
            {
                if (x == 2 && y == 2)
                {
                    continue;
                }

                this.BuildComplete(x, y, StructureKind.WoodWall, materials);
            }
        }

        // Stranger without permission cannot replace owner's wall.
        _service.Sites.PlaceBlueprint(Stranger(2, 2), 2, 1, StructureKind.WoodDoor, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.PermissionDenied);

        // Same structure type cannot replace itself.
        _service.Sites.PlaceBlueprint(Owner(2, 2), 2, 1, StructureKind.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildOutcomeCode.BlockedByExistingStructure);

        // Owner replaces wall at (2, 1) with a WoodDoor while keeping roof.
        BuildMutationOutcome placed = _service.Sites.PlaceBlueprint(Owner(2, 2), 2, 1, StructureKind.WoodDoor, StructureRotation.North);
        placed.Code.Should().Be(BuildOutcomeCode.Ok);
        _service.Sites.DeliverMaterials(Owner(2, 2), materials, 2, 1).IsSuccess.Should().BeTrue();
        _service.Sites.ApplyConstructionWork(Owner(2, 2), 2, 1, 1_000f, materials).Stage.Should().Be(ConstructionStage.Complete);

        _grid.TryGetStructure(2, 1, out StructureTile door).Should().BeTrue();
        door.Type.Should().Be(StructureKind.WoodDoor);
        _grid.Roofs.IsRoofedAt(2, 2).Should().BeTrue("a door placed over a wall maintains room enclosure");
    }

    [Fact]
    public void ApplyRepairWork_HealsDamagedStructureProgressivelyToFull()
    {
        FakeInventory materials = RichInventory();
        this.BuildComplete(1, 0, StructureKind.StoneWall, materials);
        _service.Raids.ApplyDamage(1, 0, 120f, null).IsSuccess.Should().BeTrue();

        _grid.TryGetStructure(1, 0, out StructureTile damaged).Should().BeTrue();
        damaged.CurrentDurability.Should().BeApproximately(damaged.MaxDurability - 120f, 0.01f);

        BuildMutationOutcome step = _service.Upkeep.ApplyRepairWork(Owner(), 1, 0, 5f);
        step.Code.Should().Be(BuildOutcomeCode.Ok);
        step.Progress.Should().BeGreaterThan(0f).And.BeLessThan(1f);

        BuildMutationOutcome full = _service.Upkeep.ApplyRepairWork(Owner(), 1, 0, 1_000f);
        full.Code.Should().Be(BuildOutcomeCode.Ok);
        full.Progress.Should().Be(1f);

        _grid.TryGetStructure(1, 0, out StructureTile repaired).Should().BeTrue();
        repaired.CurrentDurability.Should().Be(repaired.MaxDurability);
    }

    [Fact]
    public void TryUninstallStructure_Minifiable_RefundsFullCostAndRestoresFloor()
    {
        FakeInventory materials = RichInventory();
        this.BuildComplete(1, 0, StructureKind.WoodFloor, materials);
        this.BuildComplete(2, 0, StructureKind.WoodFloor, materials);
        this.BuildComplete(1, 0, StructureKind.Workbench, materials);

        int logsBefore = materials.CountOf("wood_log");
        BuildMutationOutcome res = _service.Upkeep.TryUninstallStructure(Owner(), 1, 0, materials, out StructureKind uninstalled);
        res.Code.Should().Be(BuildOutcomeCode.Ok);
        res.Stage.Should().Be(ConstructionStage.Removed);
        uninstalled.Should().Be(StructureKind.Workbench);

        materials.CountOf("wood_log").Should().Be(logsBefore + 6, "uninstalling a minifiable structure refunds 100% of its 6 wood_log cost");
        _grid.TryGetStructure(1, 0, out StructureTile floor).Should().BeTrue();
        floor.Type.Should().Be(StructureKind.WoodFloor);

        // Non-minifiable structures (e.g., WoodWall) reject uninstall.
        this.BuildComplete(0, 1, StructureKind.WoodWall, materials);
        _service.Upkeep.TryUninstallStructure(Owner(), 0, 1, materials, out _).Code
            .Should().Be(BuildOutcomeCode.InvalidArgument);
    }

    [Fact]
    public void ChunkDelta_Roundtrip_PreservesHoldOpenReplacementAndNoRoof()
    {
        ChunkDelta original = new(1, -2);
        ConstructionFixtures.Catalog.TryGet(StructureKind.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
        StructureTile holdOpenDoor = doorDef.CreateTile().WithDoorState(DoorState.HoldOpen);
        original.Buildings.SetStructure(2, 3, in holdOpenDoor);

        ConstructionSite site = new(StructureKind.StoneWall, StructureRotation.East, 99UL, Footprint.Tile(37, -58))
        {
            Stage = ConstructionStage.Frame,
            IsReplacement = true,
            WorkDone = 12.5f,
        };
        site.SetDelivered("stone", 4);
        original.Buildings.SetSite(5, 6, site);
        original.Buildings.SetNoRoof(4, 7, noRoof: true);

        byte[] encoded = original.Serialize(currentTick: 100UL);
        ChunkDelta restored = ChunkDelta.Deserialize(encoded, currentTick: 100UL, TestStructures.Shipped);

        restored.Buildings.Structures[ChunkDelta.ToLocalIndex(2, 3)].DoorState.Should().Be(DoorState.HoldOpen);
        ConstructionSite restoredSite = restored.Buildings.Sites[ChunkDelta.ToLocalIndex(5, 6)];
        restoredSite.Stage.Should().Be(ConstructionStage.Frame);
        restoredSite.IsReplacement.Should().BeTrue();
        restoredSite.WorkDone.Should().BeApproximately(12.5f, 0.001f);
        restoredSite.GetDelivered("stone").Should().Be(4);
        restored.Buildings.NoRoofTiles.Should().Contain(ChunkDelta.ToLocalIndex(4, 7));
    }

    private void BuildComplete(int x, int y, StructureKind type, FakeInventory materials)
    {
        _service.Sites.PlaceBlueprint(Owner(x, y), x, y, type, StructureRotation.North).IsSuccess.Should().BeTrue();
        _service.Sites.DeliverMaterials(Owner(x, y), materials, x, y).IsSuccess.Should().BeTrue();
        _service.Sites.ApplyConstructionWork(Owner(x, y), x, y, 1_000f, materials).Stage.Should().Be(ConstructionStage.Complete);
    }
}
