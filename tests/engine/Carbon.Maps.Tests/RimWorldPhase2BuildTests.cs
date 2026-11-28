// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class RimWorldPhase2BuildTests
{
    private const ulong OwnerId = 10UL;
    private const ulong StrangerId = 20UL;

    private readonly BuildingGrid _grid = new();
    private readonly ConstructionLedger _ledger = new();
    private readonly FakeConstructionEnvironment _environment = new();
    private readonly BuildPermissionTable _permissions = new();
    private readonly BuildingService _service;

    public RimWorldPhase2BuildTests() =>
        _service = new BuildingService(_grid, _ledger, ConstructionFixtures.Catalog, _environment, _permissions);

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

                this.BuildComplete(x, y, StructureType.WoodWall, materials);
            }
        }

        _grid.IsRoofedAt(2, 2).Should().BeTrue("a 3x3 enclosed room is roofed");

        // Place StoneWall directly on top of the WoodWall at (2, 1).
        BuildMutationResult placed = _service.PlaceBlueprint(Owner(2, 2), 2, 1, StructureType.StoneWall, StructureRotation.North);
        placed.Code.Should().Be(BuildResultCode.Ok);
        _ledger.TryGetSiteAt(2, 1, out _, out _, out ConstructionSite site).Should().BeTrue();
        site.IsReplacement.Should().BeTrue();

        // While the blueprint/frame is in progress, the old wall remains intact and the room stays roofed.
        _grid.TryGetStructure(2, 1, out StructureTile during).Should().BeTrue();
        during.Type.Should().Be(StructureType.WoodWall);
        _grid.IsRoofedAt(2, 2).Should().BeTrue();

        _service.DeliverMaterials(Owner(2, 2), materials, 2, 1).IsSuccess.Should().BeTrue();
        int logsBefore = materials.CountOf("wood_log");
        BuildMutationResult done = _service.ApplyConstructionWork(Owner(2, 2), 2, 1, 1_000f, materials);

        done.Stage.Should().Be(ConstructionStage.Complete);
        _grid.TryGetStructure(2, 1, out StructureTile replaced).Should().BeTrue();
        replaced.Type.Should().Be(StructureType.StoneWall);
        _grid.IsRoofedAt(2, 2).Should().BeTrue("replacing a wall keeps the room sealed and roofed");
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

                this.BuildComplete(x, y, StructureType.WoodWall, materials);
            }
        }

        // Stranger without permission cannot replace owner's wall.
        _service.PlaceBlueprint(Stranger(2, 2), 2, 1, StructureType.WoodDoor, StructureRotation.North).Code
            .Should().Be(BuildResultCode.PermissionDenied);

        // Same structure type cannot replace itself.
        _service.PlaceBlueprint(Owner(2, 2), 2, 1, StructureType.WoodWall, StructureRotation.North).Code
            .Should().Be(BuildResultCode.BlockedByExistingStructure);

        // Owner replaces wall at (2, 1) with a WoodDoor while keeping roof.
        BuildMutationResult placed = _service.PlaceBlueprint(Owner(2, 2), 2, 1, StructureType.WoodDoor, StructureRotation.North);
        placed.Code.Should().Be(BuildResultCode.Ok);
        _service.DeliverMaterials(Owner(2, 2), materials, 2, 1).IsSuccess.Should().BeTrue();
        _service.ApplyConstructionWork(Owner(2, 2), 2, 1, 1_000f, materials).Stage.Should().Be(ConstructionStage.Complete);

        _grid.TryGetStructure(2, 1, out StructureTile door).Should().BeTrue();
        door.Type.Should().Be(StructureType.WoodDoor);
        _grid.IsRoofedAt(2, 2).Should().BeTrue("a door placed over a wall maintains room enclosure");
    }

    [Fact]
    public void ApplyRepairWork_HealsDamagedStructureProgressivelyToFull()
    {
        FakeInventory materials = RichInventory();
        this.BuildComplete(1, 0, StructureType.StoneWall, materials);
        _service.ApplyDamage(1, 0, 120f, null).IsSuccess.Should().BeTrue();

        _grid.TryGetStructure(1, 0, out StructureTile damaged).Should().BeTrue();
        damaged.CurrentDurability.Should().BeApproximately(damaged.MaxDurability - 120f, 0.01f);

        BuildMutationResult step = _service.ApplyRepairWork(Owner(), 1, 0, 5f, materials);
        step.Code.Should().Be(BuildResultCode.Ok);
        step.Progress.Should().BeGreaterThan(0f).And.BeLessThan(1f);

        BuildMutationResult full = _service.ApplyRepairWork(Owner(), 1, 0, 1_000f, materials);
        full.Code.Should().Be(BuildResultCode.Ok);
        full.Progress.Should().Be(1f);

        _grid.TryGetStructure(1, 0, out StructureTile repaired).Should().BeTrue();
        repaired.CurrentDurability.Should().Be(repaired.MaxDurability);
    }

    [Fact]
    public void TryUninstallStructure_Minifiable_RefundsFullCostAndRestoresFloor()
    {
        FakeInventory materials = RichInventory();
        this.BuildComplete(1, 0, StructureType.WoodFloor, materials);
        this.BuildComplete(2, 0, StructureType.WoodFloor, materials);
        this.BuildComplete(1, 0, StructureType.Workbench, materials);

        int logsBefore = materials.CountOf("wood_log");
        BuildMutationResult res = _service.TryUninstallStructure(Owner(), 1, 0, materials, out StructureType uninstalled);
        res.Code.Should().Be(BuildResultCode.Ok);
        res.Stage.Should().Be(ConstructionStage.Removed);
        uninstalled.Should().Be(StructureType.Workbench);

        materials.CountOf("wood_log").Should().Be(logsBefore + 6, "uninstalling a minifiable structure refunds 100% of its 6 wood_log cost");
        _grid.TryGetStructure(1, 0, out StructureTile floor).Should().BeTrue();
        floor.Type.Should().Be(StructureType.WoodFloor);

        // Non-minifiable structures (e.g., WoodWall) reject uninstall.
        this.BuildComplete(0, 1, StructureType.WoodWall, materials);
        _service.TryUninstallStructure(Owner(), 0, 1, materials, out _).Code
            .Should().Be(BuildResultCode.InvalidArgument);
    }

    [Fact]
    public void ChunkDelta_V7Roundtrip_PreservesHoldOpenReplacementAndNoRoof_AndReadsV6()
    {
        ChunkDelta original = new(1, -2);
        ConstructionFixtures.Catalog.TryGet(StructureType.WoodDoor, out StructureDefinition doorDef).Should().BeTrue();
        StructureTile holdOpenDoor = doorDef.CreateTile().WithDoorState(DoorState.HoldOpen);
        original.SetStructure(2, 3, in holdOpenDoor);

        ConstructionSite site = new(StructureType.StoneWall, StructureRotation.East, 99UL, 1, 1, 1)
        {
            Stage = ConstructionStage.Frame,
            IsReplacement = true,
            WorkDone = 12.5f,
        };
        site.SetDelivered(0, 4);
        original.SetSite(5, 6, site);
        original.SetNoRoof(4, 7, noRoof: true);

        byte[] encoded = original.Serialize(currentTick: 100UL);
        ChunkDelta restored = ChunkDelta.Deserialize(encoded, currentTick: 100UL);

        restored.Structures[ChunkDelta.ToLocalIndex(2, 3)].DoorState.Should().Be(DoorState.HoldOpen);
        ConstructionSite restoredSite = restored.Sites[ChunkDelta.ToLocalIndex(5, 6)];
        restoredSite.Stage.Should().Be(ConstructionStage.Frame);
        restoredSite.IsReplacement.Should().BeTrue();
        restoredSite.WorkDone.Should().BeApproximately(12.5f, 0.001f);
        restored.IsNoRoof(4, 7).Should().BeTrue();

        // Backward-compatibility: construct a minimal valid v6 payload (format=6, empty section counts).
        byte[] v6 = new byte[15 + (6 * 2)];
        v6[0] = 6;
        BinaryPrimitives.WriteUInt16LittleEndian(v6.AsSpan(1), original.GeneratorVersion);
        BinaryPrimitives.WriteInt32LittleEndian(v6.AsSpan(3), 1);
        BinaryPrimitives.WriteInt32LittleEndian(v6.AsSpan(7), -2);
        BinaryPrimitives.WriteUInt32LittleEndian(v6.AsSpan(11), 3U);

        ChunkDelta legacy = ChunkDelta.Deserialize(v6, currentTick: 100UL);
        legacy.ChunkX.Should().Be(1);
        legacy.ChunkY.Should().Be(-2);
        legacy.Revision.Should().Be(3U);
        legacy.IsEmpty.Should().BeTrue();
    }

    private void BuildComplete(int x, int y, StructureType type, FakeInventory materials)
    {
        _service.PlaceBlueprint(Owner(x, y), x, y, type, StructureRotation.North).IsSuccess.Should().BeTrue();
        _service.DeliverMaterials(Owner(x, y), materials, x, y).IsSuccess.Should().BeTrue();
        _service.ApplyConstructionWork(Owner(x, y), x, y, 1_000f, materials).Stage.Should().Be(ConstructionStage.Complete);
    }
}
